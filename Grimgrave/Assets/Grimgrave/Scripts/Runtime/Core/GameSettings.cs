using System;
using UnityEngine;

namespace Grimgrave.Core
{
    /// <summary>
    /// Player preferences persisted between sessions.
    /// </summary>
    public static class GameSettings
    {
        private const string VolumeKey = "grimgrave.volume";
        private const string TableHeightKey = "grimgrave.tableHeight";
        private const string LeftHandedKey = "grimgrave.leftHanded";
        private const string PhysicalPiecesKey = "grimgrave.physicalPieces";
        // Table placements are kept in the headset's room space (see XRRig); older saves used a space that moved
        // every launch, so they are not read back.
        private const string TablePoseKey = "grimgrave.table.roomPose";
        private const string TableAlignedKey = "grimgrave.table.roomAligned";
        private const string BoardSizeKey = "grimgrave.board.size";

        public const float MinTableHeight = 0.5f;
        public const float MaxTableHeight = 1.1f;
        public const float DefaultTableHeight = 0.74f;

        public static event Action Changed;

        public static float Volume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            set => Save(VolumeKey, Mathf.Clamp01(value));
        }

        public static float TableHeight
        {
            get => PlayerPrefs.GetFloat(TableHeightKey, DefaultTableHeight);
            set => Save(TableHeightKey, Mathf.Clamp(value, MinTableHeight, MaxTableHeight));
        }

        /// <summary>When true the trooper's weapon hand is the left hand and teleport moves to the right grip.</summary>
        public static bool LeftHanded
        {
            get => PlayerPrefs.GetInt(LeftHandedKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(LeftHandedKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>The commander moves real pieces on their real table, watched by the table tracker's camera.</summary>
        public static bool PhysicalPieces
        {
            get => PlayerPrefs.GetInt(PhysicalPiecesKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(PhysicalPiecesKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>
        /// Where the war table sits in the player's real room (x, z and yaw in degrees, in the headset's room
        /// space), or null if it has never been placed. Saved whenever the table is lined up, calibrated or
        /// recentred, and reused every time the Watcher's table loads, so setting up is only needed once.
        /// </summary>
        public static Vector3? TablePose
        {
            get
            {
                var parts = PlayerPrefs.GetString(TablePoseKey, "").Split(',');
                if (parts.Length != 3) return null;
                var c = System.Globalization.CultureInfo.InvariantCulture;
                if (!float.TryParse(parts[0], System.Globalization.NumberStyles.Float, c, out float x) ||
                    !float.TryParse(parts[1], System.Globalization.NumberStyles.Float, c, out float z) ||
                    !float.TryParse(parts[2], System.Globalization.NumberStyles.Float, c, out float yaw)) return null;
                return new Vector3(x, z, yaw);
            }
        }

        /// <summary>True when the saved table placement was lined up with the real board's markers.</summary>
        public static bool BoardAligned => TablePose.HasValue && PlayerPrefs.GetInt(TableAlignedKey, 0) == 1;

        public static void SaveTablePose(Vector3 pose, bool alignedToBoard)
        {
            PlayerPrefs.SetString(TablePoseKey, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", pose.x, pose.y, pose.z));
            PlayerPrefs.SetInt(TableAlignedKey, alignedToBoard ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Distance between the corner markers' centres (left-right, near-far) in cm, as last reported by the tracker.</summary>
        public static Vector2 BoardSize
        {
            get
            {
                var parts = PlayerPrefs.GetString(BoardSizeKey, "").Split(',');
                var c = System.Globalization.CultureInfo.InvariantCulture;
                return parts.Length == 2 ? new Vector2(float.Parse(parts[0], c), float.Parse(parts[1], c)) : Vector2.zero;
            }
            set
            {
                PlayerPrefs.SetString(BoardSizeKey, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1}", value.x, value.y));
                PlayerPrefs.Save();
            }
        }

        private static void Save(string key, float value)
        {
            PlayerPrefs.SetFloat(key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
