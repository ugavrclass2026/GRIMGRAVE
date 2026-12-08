"""Grimgrave table tracker.

Watches the real table with a webcam, finds the red tower pieces, and sends their positions to the
Watcher's game through the VelNet room the game already uses.

Coordinates: board centimetres with the origin at the centre of the four corner markers, +x to the
Watcher's right and +y away from them. The war map is 1:100, so one board centimetre is one metre on
the battlefield: these numbers are sent to the game unchanged as field (x, z).

Run:  python table_tracker.py --width 60 --depth 45      (marker centre-to-centre distances, in cm)
Keys: q quit · t tuning sliders · m show the red mask · s save settings · d piece coordinates
      c click four corners instead of using markers · x forget clicked corners
"""

import argparse
import json
import math
import os
import struct
import sys
import time

import cv2
import numpy as np

from velnet_client import VelNetClient

HERE = os.path.dirname(os.path.abspath(__file__))
CONFIG_PATH = os.path.join(HERE, "config.json")

# Must match Grimgrave.Net.NetSession.
SERVER = ("velnet-demo.ugavel.com", 5002)
APP_NAME = "Grimgrave"
ROOM_NAME = "grimgrave-scarlet"
MSG_PIECES = 9
MSG_SITES = 10

# The upgrade platform: a circle on the table to the Watcher's right, outside the map. A piece set on it
# opens that building's tower / upgrade menu in the game. Same numbers as PhysicalBoard.cs.
PLATFORM_CENTER = (36.0, 0.0)   # 36 cm right of the map centre, level with it
PLATFORM_RADIUS = 6.0

# Marker ids: 0 far-left, 1 far-right, 2 near-right, 3 near-left (as seen from the Watcher's seat).
MARKER_NAMES = {0: "far-left", 1: "far-right", 2: "near-right", 3: "near-left"}

DEFAULTS = {
    "camera": None,           # None: use a USB webcam if one is plugged in, else the built-in camera
    "board_width_cm": 60.0,   # centre of a left marker to centre of a right marker
    "board_depth_cm": 45.0,   # centre of a near marker to centre of a far marker
    "piece_height_cm": 5.08,  # 2 inches
    "piece_diameter_cm": 2.54,
    "camera_hfov_deg": 48.0,  # Logitech C270; only used when the lens can't be worked out from the markers
    "hue_tolerance": 10,      # red hue sits at both ends of OpenCV's 0-180 hue range
    "sat_min": 120,
    "val_min": 70,
    "min_area_fraction": 0.35,  # of a piece's expected footprint in the image
    "map_half_size_cm": 31.0,   # field is 60 m across -> 60 cm map, plus a little margin
}

# Default ruin spots (FieldLayout.DefaultRuins), used as setup targets until the game sends the real ones.
DEFAULT_SITES = (
    [(11.0 * math.cos(math.radians(i * 72 + 18)), 11.0 * math.sin(math.radians(i * 72 + 18))) for i in range(5)]
    + [(21.5 * math.cos(math.radians(i * 72 + 54)), 21.5 * math.sin(math.radians(i * 72 + 54))) for i in range(5)]
)

GREEN, RED, YELLOW, WHITE, GREY, CYAN = (80, 220, 80), (60, 60, 255), (40, 220, 255), (255, 255, 255), (150, 150, 150), (230, 200, 60)

# The window is drawn at this height (pixels) and text is added afterwards, so it stays sharp when the
# small webcam picture is enlarged to fill the screen.
DISPLAY_HEIGHT = 840
FONT = cv2.FONT_HERSHEY_DUPLEX
STATUS_ROWS = 6        # the status bar keeps a fixed height so the window doesn't jump
STATUS_ROW_HEIGHT = 30


def put_label(img, text, org, scale, colour, thickness=1, background=(20, 20, 20), alpha=0.7, pad=5):
    """Text on a dark, see-through box, so it reads over a bright table."""
    (w, h), base = cv2.getTextSize(text, FONT, scale, thickness)
    x = min(max(int(org[0]), pad), max(pad, img.shape[1] - w - pad))
    y = min(max(int(org[1]), h + pad), img.shape[0] - base - pad)
    x0, y0, x1, y1 = x - pad, y - h - pad, x + w + pad, y + base + pad
    roi = img[max(y0, 0):y1, max(x0, 0):x1]
    if roi.size:
        roi[:] = (roi * (1 - alpha) + np.array(background) * alpha).astype(np.uint8)
    cv2.putText(img, text, (x, y), FONT, scale, colour, thickness, cv2.LINE_AA)
GOLD = (60, 190, 240)


def load_config(args):
    config = dict(DEFAULTS)
    if os.path.exists(CONFIG_PATH):
        with open(CONFIG_PATH) as f:
            config.update(json.load(f))
    if args.camera is not None:
        config["camera"] = args.camera
    if args.width is not None:
        config["board_width_cm"] = args.width
    if args.depth is not None:
        config["board_depth_cm"] = args.depth
    return config


def save_config(config):
    with open(CONFIG_PATH, "w") as f:
        json.dump(config, f, indent=2)
    print("Saved settings to", CONFIG_PATH)


class BoardPose:
    """Where the board is in the camera image. The camera doesn't move, so the last good pose is kept
    while a hand or piece covers a marker."""

    def __init__(self, config):
        self.config = config
        self.H = None        # image -> board (table plane)
        self.H_inv = None    # board -> image
        self.camera = None   # camera centre in board coordinates (cm, z up)
        self.focal = None
        self.from_clicks = False
        self.updated = 0.0

    def marker_board_points(self):
        w = self.config["board_width_cm"] / 2
        d = self.config["board_depth_cm"] / 2
        return {0: (-w, d), 1: (w, d), 2: (w, -d), 3: (-w, -d)}

    def update(self, centres, frame_size):
        """centres: {marker id: (u, v)} for every marker seen this frame."""
        if not all(i in centres for i in range(4)):
            return False
        self.from_clicks = False
        board = self.marker_board_points()
        img = np.array([centres[i] for i in range(4)], dtype=np.float64)
        obj2 = np.array([board[i] for i in range(4)], dtype=np.float64)
        H, _ = cv2.findHomography(img, obj2)
        if H is None:
            return False

        # Camera centre from a pose estimate. The lens's focal length comes from the markers when the camera
        # is at an angle; looking almost straight down it can't be measured, so the configured field of view
        # is used. It only affects the small height correction below, not the table-plane mapping.
        w, h = frame_size
        f = estimate_focal(np.linalg.inv(H), w, h) or (w / 2) / math.tan(math.radians(self.config["camera_hfov_deg"] / 2))
        self.focal = f
        K = np.array([[f, 0, w / 2], [0, f, h / 2], [0, 0, 1]], dtype=np.float64)
        obj3 = np.hstack([obj2, np.zeros((4, 1))])
        ok, rvec, tvec = cv2.solvePnP(obj3, img, K, None, flags=cv2.SOLVEPNP_IPPE)
        if not ok:
            return False
        R, _ = cv2.Rodrigues(rvec)
        camera = (-R.T @ tvec).ravel()
        camera[2] = abs(camera[2])

        self.H = H
        self.H_inv = np.linalg.inv(H)
        self.camera = camera
        self.updated = time.time()
        return True

    @property
    def ready(self):
        return self.H is not None

    def image_to_board(self, u, v, height=0.0):
        """Where the camera ray through pixel (u, v) is at the given height above the table."""
        p = self.H @ np.array([u, v, 1.0])
        x, y = p[0] / p[2], p[1] / p[2]
        c = self.camera
        if height <= 0 or c[2] <= height:
            return x, y
        t = (c[2] - height) / c[2]
        return c[0] + (x - c[0]) * t, c[1] + (y - c[1]) * t

    def board_to_image(self, x, y):
        p = self.H_inv @ np.array([x, y, 1.0])
        return int(round(p[0] / p[2])), int(round(p[1] / p[2]))

    def footprint_pixels(self, x, y, radius):
        """Rough area in pixels of a circle of this radius lying on the table at (x, y)."""
        c = np.array(self.board_to_image(x, y), dtype=float)
        a = np.linalg.norm(np.array(self.board_to_image(x + radius, y), dtype=float) - c)
        b = np.linalg.norm(np.array(self.board_to_image(x, y + radius), dtype=float) - c)
        return math.pi * a * b


def estimate_focal(board_to_image, w, h):
    """Focal length in pixels from one view of a flat board (Zhang's constraints, centred principal point,
    square pixels). None when the view is too straight-on to tell."""
    A = np.array([[1, 0, -w / 2], [0, 1, -h / 2], [0, 0, 1]]) @ board_to_image
    h1, h2 = A[:, 0], A[:, 1]
    estimates = []
    d = h1[2] * h2[2]
    if abs(d) > 1e-12:
        estimates.append(-(h1[0] * h2[0] + h1[1] * h2[1]) / d)
    d = h1[2] ** 2 - h2[2] ** 2
    if abs(d) > 1e-12:
        estimates.append((h2[0] ** 2 + h2[1] ** 2 - h1[0] ** 2 - h1[1] ** 2) / d)
    good = [math.sqrt(e) for e in estimates if e > 0 and 0.4 * w < math.sqrt(e) < 4 * w]
    if not good:
        return None
    # Each constraint is only trustworthy when the board is clearly tilted along that direction.
    return float(np.median(good))


class Tracker:
    def __init__(self, config, use_network):
        self.config = config
        self.pose = BoardPose(config)
        self.detector = cv2.aruco.ArucoDetector(
            cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_4X4_50), cv2.aruco.DetectorParameters())
        self.pieces = []            # board (x, y) of each piece found this frame
        self.blobs = []             # image centroids, for drawing
        self.markers_seen = {}
        self.game_sites = None      # [(x, y, status)] from the Watcher's game
        self.game_sites_time = 0.0
        self.game_setup = False     # the game is waiting for all ten pieces to be stood on the board
        self.marker_corners = ()
        self.clicking = []          # corners clicked so far during click calibration
        self.show_details = False   # d: piece coordinates and camera height, for troubleshooting
        self.display = None         # (scale, status bar height, picture width) of the last drawn window
        self.mask = None
        self.net = VelNetClient(SERVER[0], SERVER[1], APP_NAME, ROOM_NAME, self.on_message) if use_network else None
        self.last_send = 0.0

    # ---- Network -----------------------------------------------------------------------------

    def on_message(self, sender, data):
        if not data or data[0] != MSG_SITES or len(data) < 2:
            return
        count = data[1]
        sites = []
        for i in range(count):
            off = 2 + i * 9
            if off + 9 > len(data):
                break
            x, z, status = struct.unpack_from("<ffB", data, off)
            sites.append((x, z, status))
        end = 2 + count * 9
        self.game_setup = len(data) > end and data[end] == 1
        self.game_sites = sites
        self.game_sites_time = time.time()

    def send(self):
        if self.net is None or time.time() - self.last_send < 1 / 15:
            return
        self.last_send = time.time()
        payload = struct.pack("<BBffB", MSG_PIECES, 1, self.config["board_width_cm"], self.config["board_depth_cm"], min(len(self.pieces), 255))
        for x, y in self.pieces[:255]:
            payload += struct.pack("<ff", x, y)
        self.net.send_custom(payload)

    # ---- Vision ------------------------------------------------------------------------------

    def process(self, frame):
        h, w = frame.shape[:2]
        self.frame_width = w
        self.frame_height = h
        gray = cv2.cvtColor(frame, cv2.COLOR_BGR2GRAY)
        corners, ids, _ = self.detector.detectMarkers(gray)
        self.markers_seen = {}
        if ids is not None:
            for c, i in zip(corners, ids.ravel()):
                if int(i) in MARKER_NAMES:
                    self.markers_seen[int(i)] = tuple(c[0].mean(axis=0))
        self.marker_corners = corners
        # Printed markers win when all four are in view; otherwise four clicked corners stand in for them.
        if all(i in self.markers_seen for i in range(4)):
            self.pose.update(self.markers_seen, (w, h))
        elif self.clicked_corners() and (not self.pose.ready or self.pose.from_clicks):
            self.pose.update(self.clicked_corners(), (w, h))
            self.pose.from_clicks = True

        self.pieces, self.blobs = [], []
        self.mask = np.zeros((h, w), np.uint8)
        if not self.pose.ready:
            return

        cfg = self.config
        hsv = cv2.cvtColor(frame, cv2.COLOR_BGR2HSV)
        tol, s, v = int(cfg["hue_tolerance"]), int(cfg["sat_min"]), int(cfg["val_min"])
        mask = cv2.inRange(hsv, (0, s, v), (tol, 255, 255)) | cv2.inRange(hsv, (180 - tol, s, v), (180, 255, 255))

        # Only look inside the map area and on the upgrade platform.
        m = cfg["map_half_size_cm"]
        area_mask = np.zeros_like(mask)
        px, py = PLATFORM_CENTER
        r = PLATFORM_RADIUS + 1.5
        for corners in (((-m, -m), (m, -m), (m, m), (-m, m)),
                        ((px - r, py - r), (px + r, py - r), (px + r, py + r), (px - r, py + r))):
            region = np.array([self.pose.board_to_image(x, y) for x, y in corners], np.int32)
            cv2.fillConvexPoly(area_mask, region, 255)
        mask &= area_mask
        kernel = np.ones((5, 5), np.uint8)
        mask = cv2.morphologyEx(mask, cv2.MORPH_OPEN, kernel)
        mask = cv2.morphologyEx(mask, cv2.MORPH_CLOSE, kernel)
        self.mask = mask

        expected = self.pose.footprint_pixels(0, 0, cfg["piece_diameter_cm"] / 2)
        min_area = max(25.0, expected * cfg["min_area_fraction"])
        contours, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        blobs = [(c, cv2.contourArea(c)) for c in contours]
        blobs = [(c, a) for c, a in blobs if a >= min_area]
        if not blobs:
            return

        # Pieces standing together make one blob: split blobs that are much bigger than a typical one.
        typical = float(np.median([a for _, a in blobs]))
        centroids = []
        for contour, area in blobs:
            k = int(round(area / typical)) if len(blobs) >= 2 and area > typical * 1.7 else 1
            k = max(1, min(k, 10))
            if k == 1:
                mo = cv2.moments(contour)
                centroids.append((mo["m10"] / mo["m00"], mo["m01"] / mo["m00"]))
            else:
                blob_mask = np.zeros_like(mask)
                cv2.drawContours(blob_mask, [contour], -1, 255, -1)
                pts = np.column_stack(np.nonzero(blob_mask)[::-1]).astype(np.float32)
                criteria = (cv2.TERM_CRITERIA_EPS + cv2.TERM_CRITERIA_MAX_ITER, 20, 0.5)
                _, _, centres = cv2.kmeans(pts, k, None, criteria, 3, cv2.KMEANS_PP_CENTERS)
                centroids.extend((float(cx), float(cy)) for cx, cy in centres)

        half = cfg["piece_height_cm"] / 2
        for u, v in centroids:
            # A blob's centre is (roughly) the middle of the piece, half its height above the table.
            x, y = self.pose.image_to_board(u, v, half)
            if (abs(x) <= m and abs(y) <= m) or on_platform(x, y, 1.5):
                self.pieces.append((x, y))
                self.blobs.append((u, v))

    # ---- Click calibration (no printed markers) ----------------------------------------------

    # The order the corners are clicked in, as marker ids: near-left, near-right, far-right, far-left.
    CLICK_ORDER = (3, 2, 1, 0)

    def clicked_corners(self):
        saved = self.config.get("clicked_corners")
        return {int(k): tuple(v) for k, v in saved.items()} if saved and len(saved) == 4 else None

    def start_clicking(self):
        self.clicking = [None]  # [None] marks "calibrating, nothing clicked yet"

    @property
    def is_clicking(self):
        return bool(self.clicking)

    def click(self, u, v):
        points = [p for p in self.clicking if p is not None] + [(float(u), float(v))]
        if len(points) < 4:
            self.clicking = points
            return
        self.clicking = []
        self.config["clicked_corners"] = {str(i): list(p) for i, p in zip(self.CLICK_ORDER, points)}
        self.pose.H = None  # recompute from the new corners
        save_config(self.config)

    def clear_clicks(self):
        self.config.pop("clicked_corners", None)
        self.pose.H = None
        save_config(self.config)

    # ---- Drawing -----------------------------------------------------------------------------

    def draw(self, frame, show_mask, fps=0.0):
        base = cv2.cvtColor(self.mask, cv2.COLOR_GRAY2BGR) if show_mask else frame
        k = DISPLAY_HEIGHT / base.shape[0]
        view = cv2.resize(base, None, fx=k, fy=k, interpolation=cv2.INTER_LINEAR)

        def at(u, v):
            return int(round(u * k)), int(round(v * k))

        if self.marker_corners:
            cv2.aruco.drawDetectedMarkers(view, [np.asarray(c, np.float32) * np.float32(k) for c in self.marker_corners])
        for i, (u, v) in self.markers_seen.items():
            name = MARKER_NAMES[i]
            (w, h), _ = cv2.getTextSize(name, FONT, 0.6, 1)
            x, y = at(u, v)
            put_label(view, name, (x - w // 2, y + h // 2), 0.6, CYAN, alpha=0.8)  # centred on the marker

        if self.pose.ready:
            m = self.config["map_half_size_cm"] - 1
            outline = np.array([at(*self.pose.board_to_image(x, y)) for x, y in ((-m, -m), (m, -m), (m, m), (-m, m))], np.int32)
            cv2.polylines(view, [outline], True, GREY, 1, cv2.LINE_AA)
            px, py = PLATFORM_CENTER
            ring = np.array([at(*self.pose.board_to_image(px + PLATFORM_RADIUS * math.cos(a), py + PLATFORM_RADIUS * math.sin(a)))
                             for a in np.linspace(0, 2 * math.pi, 48, endpoint=False)], np.int32)
            cv2.polylines(view, [ring], True, GOLD, 2, cv2.LINE_AA)
            for x, y, status in self.sites():
                cv2.circle(view, at(*self.pose.board_to_image(x, y)), 14, site_colour(status), 2, cv2.LINE_AA)
            for (u, v), (x, y) in zip(self.blobs, self.pieces):
                cv2.drawMarker(view, at(u, v), WHITE, cv2.MARKER_CROSS, 22, 2, cv2.LINE_AA)
                if self.show_details:
                    cu, cv_ = at(u, v)
                    put_label(view, f"{x:.1f}, {y:.1f}", (cu + 14, cv_ - 12), 0.5, WHITE, pad=3)

        clicked = [p for p in self.clicking if p is not None] if self.is_clicking else list((self.clicked_corners() or {}).values())
        for (u, v) in clicked:
            cv2.circle(view, at(u, v), 9, YELLOW, 2, cv2.LINE_AA)
        if self.is_clicking:
            names = ["NEAR-LEFT", "NEAR-RIGHT", "FAR-RIGHT", "FAR-LEFT"]
            done = len([p for p in self.clicking if p is not None])
            text = f"Click the {names[done]} corner of your rectangle (as seen from the Watcher's seat)"
            put_label(view, text, (14, view.shape[0] - 20), 0.75, YELLOW)

        panel = self.draw_map(view.shape[0])
        picture = np.hstack([view, panel])

        bar_height = 14 + STATUS_ROWS * STATUS_ROW_HEIGHT
        bar = np.full((bar_height, picture.shape[1], 3), 24, np.uint8)
        for row, (text, colour) in enumerate(self.status_lines()[:STATUS_ROWS]):
            cv2.putText(bar, text, (14, 30 + row * STATUS_ROW_HEIGHT), FONT, 0.7, colour, 1, cv2.LINE_AA)
        fps_text = f"{fps:.0f} fps"
        (w, _), _ = cv2.getTextSize(fps_text, FONT, 0.6, 1)
        cv2.putText(bar, fps_text, (bar.shape[1] - w - 14, 30), FONT, 0.6, GREY, 1, cv2.LINE_AA)

        # Lets mouse clicks on the window be turned back into camera pixels.
        self.display = (k, bar_height, view.shape[1])
        return np.vstack([bar, picture])

    def sites(self):
        if self.game_sites is not None and time.time() - self.game_sites_time < 3:
            return self.game_sites
        return [(x, y, 0) for x, y in DEFAULT_SITES]

    def draw_map(self, height):
        """A top-down view of the board as the tracker understands it (Watcher's seat at the bottom)."""
        size = height
        panel = np.full((size, size, 3), 30, np.uint8)
        scale = size / 95.0  # 95 cm across: the map, its corner markers and the upgrade platform to its right

        def to_px(x, y):
            return int((x + 40) * scale), int(size / 2 - y * scale)

        def centred_text(text, centre_x, y, scale, colour):
            (w, _), _ = cv2.getTextSize(text, FONT, scale, 1)
            cv2.putText(panel, text, (int(centre_x - w / 2), int(y)), FONT, scale, colour, 1, cv2.LINE_AA)

        cv2.rectangle(panel, to_px(-30, 30), to_px(30, -30), (70, 70, 70), 1)
        cv2.circle(panel, to_px(0, 0), int(3 * scale), GREY, 1, cv2.LINE_AA)
        cv2.circle(panel, to_px(*PLATFORM_CENTER), int(PLATFORM_RADIUS * scale), GOLD, 2, cv2.LINE_AA)
        lx, ly = to_px(PLATFORM_CENTER[0], PLATFORM_CENTER[1] - PLATFORM_RADIUS - 4)
        centred_text("upgrade", lx, ly, 0.6, GOLD)
        for i, (x, y) in self.pose.marker_board_points().items():
            colour = CYAN if i in self.markers_seen else GREY
            cv2.rectangle(panel, to_px(x - 2, y + 2), to_px(x + 2, y - 2), colour, 2)
        for x, y, status in self.sites():
            cv2.circle(panel, to_px(x, y), int(1.6 * scale), site_colour(status), 2, cv2.LINE_AA)
        for x, y in self.pieces:
            cv2.circle(panel, to_px(x, y), int(1.27 * scale), (40, 40, 230), -1, cv2.LINE_AA)
        centred_text("Watcher", to_px(0, 0)[0], size - 14, 0.7, GREY)
        return panel

    def platform_in_view(self):
        """True when the whole upgrade platform is inside the camera picture."""
        if not self.pose.ready:
            return True  # nothing to say until the board is found
        w, h = getattr(self, "frame_width", 0), getattr(self, "frame_height", 0)
        px, py = PLATFORM_CENTER
        r = PLATFORM_RADIUS
        for x, y in ((px - r, py), (px + r, py), (px, py - r), (px, py + r)):
            u, v = self.pose.board_to_image(x, y)
            if not (0 <= u < w and 0 <= v < h):
                return False
        return True

    def status_lines(self):
        lines = []
        if self.net is None:
            lines.append(("Network off (--no-net)", GREY))
        else:
            n = len(self.net.others)
            ok = self.net.in_room
            text = f"Connected - {n} game{'' if n == 1 else 's'} in the room" if ok else self.net.status
            lines.append((text, GREEN if ok and n else YELLOW))
        missing = [MARKER_NAMES[i] for i in range(4) if i not in self.markers_seen]
        if not self.pose.ready:
            lines.append(("Show all four corner markers, or press C to click four corners instead", RED))
        elif self.pose.from_clicks:
            w, d = self.config["board_width_cm"], self.config["board_depth_cm"]
            lines.append((f"Using clicked corners ({w:g} x {d:g} cm). C to redo, X to clear", GREEN))
        elif missing:
            lines.append(("Covered: " + ", ".join(missing) + " (using last position)", YELLOW))
        else:
            c = self.pose.camera
            fov = math.degrees(2 * math.atan(self.frame_width / 2 / self.pose.focal)) if self.pose.focal else 0
            detail = f" (camera {c[2]:.0f} cm above it, lens {fov:.0f} deg)" if self.show_details else ""
            lines.append(("Board found - all four corner markers seen" + detail, GREEN))
        lines.append((f"Pieces: {len(self.pieces)}", WHITE))
        if self.pose.ready and not self.platform_in_view():
            lines.append(("Upgrade platform (gold ring) is out of view: aim the camera so it's in the picture", RED))
        live = self.game_sites is not None and time.time() - self.game_sites_time < 3
        if live and self.game_setup:
            on_map = sum(1 for x, y in self.pieces if not on_platform(x, y, 1.5))
            lines.append((f"Setup: stand all 10 pieces on the map, spread apart ({on_map}/10)", YELLOW))
        if live:
            lines.append(("Circles: towers in the game  (green = in place, red = can't go there, gold = upgrading)", GREY))
        else:
            lines.append(("Circles: starting spots (game not sending yet)", GREY))
        return lines


def site_colour(status):
    # 0 no piece, 1 piece on it, 2 piece moved and settling, 3 piece somewhere the tower can't go,
    # 4 piece on the upgrade platform
    return {1: GREEN, 2: YELLOW, 3: RED, 4: GOLD}.get(status, GREY)


def on_platform(x, y, margin=0.0):
    return math.hypot(x - PLATFORM_CENTER[0], y - PLATFORM_CENTER[1]) <= PLATFORM_RADIUS + margin


def open_camera(index):
    cap = cv2.VideoCapture(index, cv2.CAP_DSHOW) if sys.platform == "win32" else cv2.VideoCapture(index)
    cap.set(cv2.CAP_PROP_FOURCC, cv2.VideoWriter_fourcc(*"MJPG"))
    cap.set(cv2.CAP_PROP_FRAME_WIDTH, 1280)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 720)
    return cap


def add_tuning_window(config):
    cv2.namedWindow("Tuning")
    sliders = [("hue tolerance", "hue_tolerance", 30), ("saturation min", "sat_min", 255), ("brightness min", "val_min", 255)]
    for label, key, top in sliders:
        cv2.createTrackbar(label, "Tuning", int(config[key]), top, lambda value, k=key: config.__setitem__(k, value))


def main():
    parser = argparse.ArgumentParser(description="Tracks the red tower pieces on the table for Grimgrave.")
    parser.add_argument("--camera", type=int, help="camera index (0 is usually the built-in one, 1 a USB webcam)")
    parser.add_argument("--width", type=float, help="left-right distance between marker centres (or clicked corners), cm")
    parser.add_argument("--depth", type=float, help="near-far distance between marker centres (or clicked corners), cm")
    parser.add_argument("--no-net", action="store_true", help="don't connect to the game server")
    parser.add_argument("--image", help="process a photo instead of the camera (for testing)")
    args = parser.parse_args()

    config = load_config(args)
    if args.width is not None or args.depth is not None or args.camera is not None:
        save_config(config)  # remember the board size and camera for next time
    tracker = Tracker(config, use_network=not args.no_net and not args.image)
    print(f"Board: markers {config['board_width_cm']} cm apart left-right, {config['board_depth_cm']} cm near-far.")

    if args.image:
        frame = cv2.imread(args.image)
        if frame is None:
            sys.exit(f"Could not read {args.image}")
        tracker.process(frame)
        print("Markers seen:", sorted(tracker.markers_seen))
        print("Pieces (cm):", [(round(x, 1), round(y, 1)) for x, y in tracker.pieces])
        out = tracker.draw(frame, False)
        path = os.path.splitext(args.image)[0] + "_tracked.png"
        cv2.imwrite(path, out)
        print("Wrote", path)
        return

    if config["camera"] is None:
        # Index 0 is usually the laptop's own camera, so look for a USB webcam first.
        for index in (1, 2, 0):
            cap = open_camera(index)
            if cap.isOpened() and cap.read()[0]:
                print(f"Using camera {index}" + (" (built-in?)" if index == 0 else " (USB webcam?)") +
                      ". Wrong one? Run with --camera N to pick another.")
                break
            cap.release()
        else:
            sys.exit("No camera found. Plug in the webcam, or try --camera 0, 1 or 2.")
    else:
        cap = open_camera(config["camera"])
        if not cap.isOpened():
            sys.exit(f"Could not open camera {config['camera']}. Try --camera 1 (or 2).")

    show_mask = False
    tuning = False
    window = "Grimgrave table tracker"
    cv2.namedWindow(window, cv2.WINDOW_NORMAL)

    def on_mouse(event, x, y, flags, param):
        if event != cv2.EVENT_LBUTTONDOWN or not tracker.is_clicking or tracker.display is None:
            return
        k, top, width = tracker.display
        if y >= top and x < width:
            tracker.click(x / k, (y - top) / k)

    cv2.setMouseCallback(window, on_mouse)
    frames, fps, fps_time = 0, 0.0, time.time()
    while True:
        ok, frame = cap.read()
        if not ok:
            print("Camera stopped sending frames; retrying...")
            time.sleep(0.5)
            cap.release()
            cap = open_camera(config["camera"])
            continue
        tracker.process(frame)
        tracker.send()

        frames += 1
        if time.time() - fps_time >= 1:
            fps, frames, fps_time = frames / (time.time() - fps_time), 0, time.time()
        out = tracker.draw(frame, show_mask, fps)
        cv2.imshow(window, out)

        key = cv2.waitKey(1) & 0xFF
        if key in (ord("q"), 27) or cv2.getWindowProperty(window, cv2.WND_PROP_VISIBLE) < 1:
            break
        if key == ord("m"):
            show_mask = not show_mask
        if key == ord("d"):
            tracker.show_details = not tracker.show_details
        if key == ord("t") and not tuning:
            tuning = True
            add_tuning_window(config)
        if key == ord("s"):
            save_config(config)
        if key == ord("c"):
            tracker.start_clicking()
        if key == ord("x"):
            tracker.clear_clicks()

    cap.release()
    cv2.destroyAllWindows()
    if tracker.net:
        tracker.net.close()


if __name__ == "__main__":
    main()
