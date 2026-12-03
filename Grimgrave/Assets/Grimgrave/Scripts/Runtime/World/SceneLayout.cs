using Grimgrave.Commander;
using UnityEngine;

namespace Grimgrave.World
{
    /// <summary>
    /// The Game scene's hand-editable layout: the battlefield scenery, the strategy room with its war table,
    /// and the markers that tell the game where ruins stand and where players start. Move anything here in the
    /// editor and the game uses it. The chapel must stay at the world origin and the field size is fixed.
    /// </summary>
    public sealed class SceneLayout : MonoBehaviour
    {
        [Header("Scenery")]
        [Tooltip("Everything the trooper sees. Disabled while playing as the commander.")]
        [SerializeField] private GameObject fieldScenery;
        [Tooltip("The commander's room. Disabled while playing as the trooper.")]
        [SerializeField] private GameObject strategyRoom;
        [SerializeField] private WarTable warTable;
        [Tooltip("Where the fireplace crackle plays from.")]
        [SerializeField] private Transform hearth;

        [Header("Gameplay markers")]
        [SerializeField] private Transform[] ruins;
        [SerializeField] private Transform trooperSpawn;
        [SerializeField] private Transform armory;
        [SerializeField] private Transform commanderSeat;

        public GameObject FieldScenery => fieldScenery;
        public GameObject StrategyRoom => strategyRoom;
        public WarTable WarTable => warTable;
        public Transform Hearth => hearth;
        public Transform[] Ruins => ruins;
        public Transform TrooperSpawn => trooperSpawn;
        public Transform Armory => armory;
        public Transform CommanderSeat => commanderSeat;

        /// <summary>Wires up a freshly composed layout (scene baking or the runtime fallback).</summary>
        public void Assign(GameObject field, GameObject room, WarTable table, Transform fireplace, Transform[] ruinMarkers,
            Transform spawn, Transform rack, Transform seat)
        {
            fieldScenery = field;
            strategyRoom = room;
            warTable = table;
            hearth = fireplace;
            ruins = ruinMarkers;
            trooperSpawn = spawn;
            armory = rack;
            commanderSeat = seat;
        }
    }
}
