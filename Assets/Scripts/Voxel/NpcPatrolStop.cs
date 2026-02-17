using UnityEngine;

namespace Suburbia.Voxel
{
    public readonly struct NpcPatrolStop
    {
        public readonly Vector3 PositionWorld;
        public readonly Vector3 LookTargetWorld;
        public readonly bool IsDoor;
        public readonly int HouseIndex;

        public NpcPatrolStop(Vector3 positionWorld, Vector3 lookTargetWorld, bool isDoor, int houseIndex = -1)
        {
            PositionWorld = positionWorld;
            LookTargetWorld = lookTargetWorld;
            IsDoor = isDoor;
            HouseIndex = houseIndex;
        }
    }
}
