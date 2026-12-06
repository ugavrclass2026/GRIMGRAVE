using UnityEngine;

namespace Grimgrave.FieldEvents
{
    /// <summary>
    /// Online Commander only: a stand-in for an event running on the host. It has no gameplay of its own,
    /// just the details the war map shows.
    /// </summary>
    public sealed class ReplicaFieldEvent : FieldEvent
    {
        public struct State
        {
            public int NetId;
            public FieldEventKind Kind;
            public Vector3 Position;
            public string Title;
            public string Objective;
            public float? TimeRemaining;
        }

        private State state;

        public override FieldEventKind Kind => state.Kind;
        public override string Title => state.Title;
        public override string Objective => state.Objective;
        public override float? TimeRemaining => state.TimeRemaining;

        public void Apply(State value)
        {
            state = value;
            transform.position = value.Position;
        }

        public void Finish() => End();
    }
}
