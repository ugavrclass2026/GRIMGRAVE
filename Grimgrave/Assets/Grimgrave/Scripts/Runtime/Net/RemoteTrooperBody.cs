using Grimgrave.Trooper;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.Net
{
    /// <summary>
    /// Online Commander only: the trooper's body is the other player, so it simply stands wherever the
    /// host last reported. The war map reads it like any other trooper.
    /// </summary>
    public sealed class RemoteTrooperBody : MonoBehaviour, ITrooperBody
    {
        private Vector3 feet;
        private Vector3 head;

        public Vector3 FeetPosition => feet;
        public Vector3 HeadPosition => head;

        public static RemoteTrooperBody Create(TrooperUnit unit)
        {
            var body = new GameObject("Remote Trooper").AddComponent<RemoteTrooperBody>();
            body.feet = FieldLayout.TrooperSpawn.position;
            body.head = body.feet + Vector3.up * 1.7f;
            unit.Initialize(body);
            return body;
        }

        public void SetPose(Vector3 feetPosition, Vector3 headPosition)
        {
            feet = feetPosition;
            head = headPosition;
        }

        public void Respawn(Vector3 position) => SetPose(position, position + Vector3.up * 1.7f);
        public void OnDeath() { }
    }
}
