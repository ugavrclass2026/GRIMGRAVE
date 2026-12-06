using System;
using System.Collections.Generic;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// Map pings: the commander points at the map and a beacon rises on the field.
    /// TEMPORARY: this stands in for voice chat so the AI trooper can be directed. Remove it once
    /// multiplayer is in place.
    /// </summary>
    public sealed class PingSystem : MonoBehaviour
    {
        public const float Lifetime = 12f;

        public sealed class Ping
        {
            public Vector3 Position;
            public float Remaining;
            public GameObject FieldBeacon;
        }

        private readonly List<Ping> pings = new List<Ping>();

        public IReadOnlyList<Ping> Active => pings;
        /// <summary>The most recent live ping, which the AI trooper treats as an order.</summary>
        public Ping Latest => pings.Count > 0 ? pings[pings.Count - 1] : null;

        public event Action<Ping> Pinged;

        public void Place(Vector3 fieldPosition)
        {
            var ping = new Ping { Position = FieldLayout.Clamp(fieldPosition, 0.5f), Remaining = Lifetime };
            if (Game.LocalRole == PlayerRole.Trooper)
            {
                ping.FieldBeacon = VisualFactory.CreateMesh("Ping", ModelLibrary.Beacon(), transform,
                    Effects.BeaconMaterial(Palette.Spectral), Layers.Field);
                ping.FieldBeacon.transform.position = ping.Position;
                ping.FieldBeacon.transform.localScale = new Vector3(1.6f, 60f, 1.6f);
                Effects.Ring(ping.Position + Vector3.up * 0.05f, 3f, Palette.Spectral, 1.5f);
                SoundPlayer.PlayGlobal(SoundId.Ping, 0.7f);
            }
            if (Net.NetSession.IsReplica) Net.NetSession.Send(Net.NetCommands.Ping(ping.Position));
            pings.Add(ping);
            if (pings.Count > 3) Remove(pings[0]);
            Pinged?.Invoke(ping);
        }

        /// <summary>Marks a ping as handled, e.g. when the AI trooper reaches it.</summary>
        public void Remove(Ping ping)
        {
            if (ping.FieldBeacon != null) Destroy(ping.FieldBeacon);
            pings.Remove(ping);
        }

        private void Update()
        {
            for (int i = pings.Count - 1; i >= 0; i--)
            {
                var ping = pings[i];
                ping.Remaining -= Time.deltaTime;
                if (ping.FieldBeacon != null)
                    ping.FieldBeacon.transform.localScale = new Vector3(1.6f, 60f * Mathf.Clamp01(ping.Remaining / 2f), 1.6f);
                if (ping.Remaining <= 0f) Remove(ping);
            }
        }
    }
}
