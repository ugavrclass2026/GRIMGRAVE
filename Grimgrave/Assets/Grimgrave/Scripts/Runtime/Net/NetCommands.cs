using System.Collections.Generic;
using System.IO;
using Grimgrave.Core;
using Grimgrave.Towers;
using UnityEngine;

namespace Grimgrave.Net
{
    /// <summary>
    /// The Commander's orders, as small messages to the host. The host carries each one out by calling the
    /// same method the Commander's own menu called, so the rules (cost, valid states) are checked again there.
    /// </summary>
    public static class NetCommands
    {
        private const byte Order_ = 1;
        private const byte CancelOrder_ = 2;
        private const byte Upgrade_ = 3;
        private const byte CancelUpgrade_ = 4;
        private const byte BeginMove_ = 5;
        private const byte EndMove_ = 6;
        private const byte Ping_ = 7;
        private const byte Board_ = 8;
        private const byte Start_ = 9;
        private const byte Lobby_ = 10;

        public static byte[] Order(int site, TowerType type) => new[] { NetSession.MsgCommand, Order_, (byte)site, (byte)type };
        public static byte[] CancelOrder(int site) => new[] { NetSession.MsgCommand, CancelOrder_, (byte)site };
        public static byte[] Upgrade(int site, UpgradePath path) => new[] { NetSession.MsgCommand, Upgrade_, (byte)site, (byte)path };
        public static byte[] CancelUpgrade(int site) => new[] { NetSession.MsgCommand, CancelUpgrade_, (byte)site };
        public static byte[] BeginMove(int site) => new[] { NetSession.MsgCommand, BeginMove_, (byte)site };
        public static byte[] EndMove(int site, Vector3 position) => WithPosition(EndMove_, site, position);
        public static byte[] Ping(Vector3 position) => WithPosition(Ping_, 0, position);

        /// <summary>The Commander pressed Start: begin the match for both players.</summary>
        public static byte[] Start() => new[] { NetSession.MsgCommand, Start_, (byte)0 };

        /// <summary>Before the start: whether the Commander is ready, and a line for the Trooper's screen.</summary>
        public static byte[] Lobby(bool ready, string status)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(NetSession.MsgCommand);
            writer.Write(Lobby_);
            writer.Write((byte)(ready ? 1 : 0));
            writer.Write(status ?? "");
            return stream.ToArray();
        }

        /// <summary>Physical pieces setup: the ten ruins stand where the Commander's pieces are.</summary>
        public static byte[] Board(IReadOnlyList<Vector3> ruins)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(NetSession.MsgCommand);
            writer.Write(Board_);
            writer.Write((byte)(ruins?.Count ?? 0));
            if (ruins != null)
                foreach (var p in ruins)
                {
                    writer.Write(p.x);
                    writer.Write(p.z);
                }
            return stream.ToArray();
        }

        /// <summary>Stands the ruins where the pieces are, on whichever machine runs the simulation.</summary>
        public static void ApplyBoard(IReadOnlyList<Vector3> ruins)
        {
            if (ruins != null && ruins.Count > 0) Game.Towers.PlaceRuins(ruins);
        }

        private static byte[] WithPosition(byte command, int site, Vector3 position)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(NetSession.MsgCommand);
            writer.Write(command);
            writer.Write((byte)site);
            writer.Write(position.x);
            writer.Write(position.z);
            return stream.ToArray();
        }

        /// <summary>Host only: carries out one order from the Commander.</summary>
        public static void Execute(BinaryReader reader)
        {
            if (Game.Towers == null) return;
            byte command = reader.ReadByte();
            int index = reader.ReadByte();
            var sites = Game.Towers.Sites;
            var site = index < sites.Count ? sites[index] : null;

            switch (command)
            {
                case Order_:
                    site?.TryOrder(Game.Database.Get((TowerType)reader.ReadByte()));
                    break;
                case CancelOrder_:
                    site?.CancelOrder();
                    break;
                case Upgrade_:
                    site?.TryOrderUpgrade((UpgradePath)reader.ReadByte());
                    break;
                case CancelUpgrade_:
                    site?.CancelUpgrade();
                    break;
                case BeginMove_:
                    site?.BeginMove();
                    break;
                case EndMove_:
                    var target = new Vector3(reader.ReadSingle(), 0f, reader.ReadSingle());
                    if (site == null) break;
                    // The Commander already checked the spot; if the field changed since, put it back where it was.
                    if (!Game.Towers.ValidatePlacement(site, target, out _)) target = site.Position;
                    site.EndMove(target);
                    break;
                case Ping_:
                    Game.Pings.Place(new Vector3(reader.ReadSingle(), 0f, reader.ReadSingle()));
                    break;
                case Board_:
                    // index holds the number of ruins here
                    var ruins = new List<Vector3>();
                    for (int i = 0; i < index; i++) ruins.Add(new Vector3(reader.ReadSingle(), 0f, reader.ReadSingle()));
                    ApplyBoard(ruins);
                    break;
                case Start_:
                    Game.Manager.StartMatch();
                    break;
                case Lobby_:
                    // index holds the ready flag here
                    Game.Manager.SetCommanderStatus(index != 0, reader.ReadString());
                    break;
            }
        }
    }
}
