using System.Collections.Generic;

namespace RogueForge
{
    public sealed class FitnessBreakdown
    {
        private readonly List<RoomInfo> rooms = new();

        private readonly List<string> hardConstraintErrors = new();

        public double TotalScore { get; internal set; }

        public double ConnectivityScore { get; internal set; }

        public double RoomCountScore { get; internal set; }

        public double RoomSizeScore { get; internal set; }

        public double CorridorScore { get; internal set; }

        public double PatternConsistencyScore { get; internal set; }

        public double TreasureScore { get; internal set; }

        public int RoomCount { get; internal set; }

        public int AccessibleRooms { get; internal set; }

        public int SmallRoomCount { get; internal set; }

        public int TotalRoomFloorCells { get; internal set; }

        public int ReachableRoomFloorCells { get; internal set; }

        public int TotalWalkableCells { get; internal set; }

        public int ReachableWalkableCells { get; internal set; }

        public int CorridorCells { get; internal set; }

        public int MatchingPatternWindows { get; internal set; }

        public int TotalPatternWindows { get; internal set; }

        public double ActualCorridorRatio { get; internal set; }

        public double TargetCorridorRatio { get; internal set; }

        public double ExplorationScore { get; internal set; }

        public int BranchPointCount { get; internal set; }

        public int TreasureRoomCount { get; internal set; }

        public int TreasureDistance { get; internal set; } = -1;

        public int MaxDistanceFromStart { get; internal set; }

        public IReadOnlyList<RoomInfo> Rooms => rooms;

        public IReadOnlyList<string> HardConstraintErrors => hardConstraintErrors;

        public bool HardConstraintsSatisfied => hardConstraintErrors.Count == 0;

        internal void SetRooms(List<RoomInfo> detectedRooms)
        {
            rooms.Clear();
            rooms.AddRange(detectedRooms);

            RoomCount = rooms.Count;
        }

        internal void AddHardConstraintError(string error)
        {
            hardConstraintErrors.Add(error);
        }
    }
}