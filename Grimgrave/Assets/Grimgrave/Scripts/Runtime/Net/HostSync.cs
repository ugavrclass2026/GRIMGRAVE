using Grimgrave.AI;
using UnityEngine;

namespace Grimgrave.Net
{
    /// <summary>
    /// On the Trooper's machine in an online match: carries out the Commander's orders and sends the
    /// Commander a snapshot of the game ten times a second. If the Commander leaves, the AI takes over.
    /// </summary>
    public sealed class HostSync : MonoBehaviour
    {
        private const float SendInterval = 0.1f;
        private float timer;

        private void OnEnable()
        {
            NetSession.CommandReceived += NetCommands.Execute;
            NetSession.PartnerLeft += HandlePartnerLeft;
        }

        private void OnDisable()
        {
            NetSession.CommandReceived -= NetCommands.Execute;
            NetSession.PartnerLeft -= HandlePartnerLeft;
        }

        private void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f || !NetSession.IsHost) return;
            timer = SendInterval;
            try
            {
                NetSession.Send(Snapshot.Capture());
            }
            catch (System.Exception e)
            {
                Debug.LogException(e); // skip this snapshot; the next one is 0.1 s away
            }
        }

        private void HandlePartnerLeft()
        {
            Debug.Log("[Grimgrave] The Commander left; the AI commander takes over.");
            if (GetComponent<AICommander>() == null) gameObject.AddComponent<AICommander>();
            enabled = false;
        }
    }
}
