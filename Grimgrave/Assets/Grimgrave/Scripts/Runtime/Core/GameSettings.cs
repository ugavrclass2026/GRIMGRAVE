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

        private static void Save(string key, float value)
        {
            PlayerPrefs.SetFloat(key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
