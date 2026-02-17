using UnityEngine;

namespace Suburbia.Voxel
{
    public readonly struct HouseResidentPlan
    {
        public readonly int HouseIndex;
        public readonly Vector3 SeatWorld;
        public readonly Vector3 DoorAnswerWorld;
        public readonly Vector3 DoorFaceWorld;

        public HouseResidentPlan(int houseIndex, Vector3 seatWorld, Vector3 doorAnswerWorld, Vector3 doorFaceWorld)
        {
            HouseIndex = houseIndex;
            SeatWorld = seatWorld;
            DoorAnswerWorld = doorAnswerWorld;
            DoorFaceWorld = doorFaceWorld;
        }
    }
}
