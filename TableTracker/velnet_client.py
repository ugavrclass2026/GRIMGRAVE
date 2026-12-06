"""A small VelNet client: logs in, joins one room, and sends custom messages to the others in it.

It speaks the same TCP protocol as the VelNet Unity package (2.0.x, server version 2), so the game
receives these messages through VelNetManager.CustomMessageReceived like any other player's.
"""

import socket
import struct
import threading
import time
import uuid

# Client -> server
MESSAGE_LOGIN = 0
MESSAGE_JOINROOM = 2
MESSAGE_OTHERS = 3
# VelNet's inner message type for custom data (VelNetManager.MessageType.Custom)
VELNET_CUSTOM = 8


class VelNetClient:
    def __init__(self, host, port, app, room, on_message=None):
        self.host = host
        self.port = port
        self.app = app
        self.room = room
        self.on_message = on_message  # called as on_message(sender_id, payload_bytes) from the reader thread
        self.status = "Connecting..."
        self.user_id = -1
        self.in_room = False
        self.others = set()
        self._sock = None
        self._send_lock = threading.Lock()
        self._stop = False
        self._device_id = "table-tracker-" + uuid.uuid4().hex[:8]
        threading.Thread(target=self._run, daemon=True).start()

    # ---- Public ------------------------------------------------------------------------------

    def send_custom(self, payload: bytes):
        """Sends payload to everyone else in the room (reliable, over TCP)."""
        if not self.in_room:
            return False
        inner = struct.pack("<Bi", VELNET_CUSTOM, len(payload)) + payload
        frame = struct.pack(">Bi", MESSAGE_OTHERS, len(inner)) + inner
        return self._send(frame)

    def close(self):
        self._stop = True
        if self._sock:
            try:
                self._sock.close()
            except OSError:
                pass

    # ---- Connection loop ---------------------------------------------------------------------

    def _run(self):
        while not self._stop:
            try:
                self.status = f"Connecting to {self.host}:{self.port}..."
                self._sock = socket.create_connection((self.host, self.port), timeout=8)
                self._sock.settimeout(None)
                self._sock.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
                self._login()
                self._read_loop()
            except Exception as e:  # network errors of any kind: wait and try again
                if self._stop:
                    return
                self.status = f"Server unreachable ({type(e).__name__}). Retrying..."
            self.in_room = False
            self.user_id = -1
            self.others.clear()
            time.sleep(3)

    def _send(self, data: bytes):
        sock = self._sock
        if sock is None:
            return False
        try:
            with self._send_lock:
                sock.sendall(data)
            return True
        except OSError:
            return False

    def _login(self):
        device = self._device_id.encode()
        app = self.app.encode()
        self._send(bytes([MESSAGE_LOGIN, len(device)]) + device + bytes([len(app)]) + app)
        self.status = "Logging in..."

    def _join(self):
        room = self.room.encode()
        self._send(bytes([MESSAGE_JOINROOM, len(room)]) + room)
        self.status = "Joining room..."

    # ---- Reading -----------------------------------------------------------------------------

    def _read_exact(self, n):
        data = bytearray()
        while len(data) < n:
            chunk = self._sock.recv(n - len(data))
            if not chunk:
                raise ConnectionError("server closed the connection")
            data.extend(chunk)
        return bytes(data)

    def _int(self):
        return struct.unpack(">i", self._read_exact(4))[0]

    def _byte(self):
        return self._read_exact(1)[0]

    def _short_string(self):
        return self._read_exact(self._byte()).decode("utf-8", "replace")

    def _read_loop(self):
        while not self._stop:
            kind = self._byte()
            if kind == 0:  # LOGGED_IN: user id, server version
                self.user_id = self._int()
                self._int()
                self._join()
            elif kind == 1:  # ROOM_LIST
                self._read_exact(self._int())
            elif kind == 2:  # PLAYER_JOINED
                self.others.add(self._int())
                self._short_string()
            elif kind == 3:  # DATA_MESSAGE
                sender = self._int()
                data = self._read_exact(self._int())
                if self.on_message and len(data) >= 5 and data[0] == VELNET_CUSTOM:
                    n = struct.unpack("<i", data[1:5])[0]
                    try:
                        self.on_message(sender, data[5:5 + n])
                    except Exception as e:
                        print("Message handler error:", e)
            elif kind == 4:  # MASTER_MESSAGE
                self._int()
            elif kind == 5:  # YOU_JOINED: player ids, room name
                ids = [self._int() for _ in range(self._int())]
                self._short_string()
                self.others = {i for i in ids if i != self.user_id}
                self.in_room = True
                self.status = "In room"
            elif kind == 6:  # PLAYER_LEFT
                self.others.discard(self._int())
                self._short_string()
            elif kind == 7:  # YOU_LEFT
                self._short_string()
                self.in_room = False
            elif kind == 8:  # ROOM_DATA
                self._short_string()
                for _ in range(self._int()):
                    self._int()
                    self._short_string()
            else:
                raise ConnectionError(f"unknown message type {kind}")
