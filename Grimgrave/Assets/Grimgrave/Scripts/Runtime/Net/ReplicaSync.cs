using System.IO;
using Grimgrave.Core;
using UnityEngine;

namespace Grimgrave.Net
{
    /// <summary>
    /// On the Commander's machine in an online match: applies the host's snapshots to the local game, which
    /// only displays them. If the Trooper leaves, there is no game left to show, so it returns to the menu.
    /// </summary>
    public sealed class ReplicaSync : MonoBehaviour
    {
        private RemoteTrooperBody trooperBody;

        public void Initialize(RemoteTrooperBody body) => trooperBody = body;

        private void OnEnable()
        {
            Snapshot.Reset();
            NetSession.SnapshotReceived += Apply;
            NetSession.PartnerLeft += HandlePartnerLeft;
        }

        private void OnDisable()
        {
            NetSession.SnapshotReceived -= Apply;
            NetSession.PartnerLeft -= HandlePartnerLeft;
        }

        private void Apply(BinaryReader reader) => Snapshot.Apply(reader, trooperBody);

        private void HandlePartnerLeft()
        {
            Debug.Log("[Grimgrave] The Trooper left the match.");
            GameSession.ReturnToMenu();
        }
    }
}
