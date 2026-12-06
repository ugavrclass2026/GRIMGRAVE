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
        private const string BoardAlignedKey = "grimgrave.board.aligned";
        private const string BoardPoseKey = "grimgrave.board.pose";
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
        /// Where the war table sits relative to the player's tracking space after lining it up with the real
        /// board: x, z and yaw (degrees), or null if it hasn't been lined up.
        /// </summary>
        public static Vector3? BoardPose
        {
            get
            {
                if (PlayerPrefs.GetInt(BoardAlignedKey, 0) != 1) return null;
                var parts = PlayerPrefs.GetString(BoardPoseKey, "").Split(',');
                if (parts.Length != 3) return null;
                var c = System.Globalization.CultureInfo.InvariantCulture;
                return new Vector3(float.Parse(parts[0], c), float.Parse(parts[1], c), float.Parse(parts[2], c));
            }
            set
            {
                PlayerPrefs.SetInt(BoardAlignedKey, value.HasValue ? 1 : 0);
                if (value.HasValue)
                {
                    var v = value.Value;
                    PlayerPrefs.SetString(BoardPoseKey, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", v.x, v.y, v.z));
                }
                PlayerPrefs.Save();
            }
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
