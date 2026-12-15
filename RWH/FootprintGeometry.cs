using System;

namespace RealisticWorkplacesAndHouseholds
{
    public static class FootprintGeometry
    {
        public static float LimitReduction(float rawFactor, int maximumReductionPercent)
        {
            if (float.IsNaN(rawFactor) || float.IsInfinity(rawFactor)) return 1f;
            int limit = Math.Max(0, Math.Min(25, maximumReductionPercent));
            return Math.Max(1f - limit / 100f, Math.Min(1f, rawFactor));
        }

        // Prefab SubArea ranges are [start, end), without a duplicate closing node.
        public static bool TryGetRingLength(int start, int endExclusive, int nodeCount, out int length)
        {
            length = 0;
            if (start < 0 || endExclusive > nodeCount || endExclusive < start)
                return false;
            length = endExclusive - start;
            return length >= 3;
        }

        public static bool CrossesRay(float pointX, float pointZ, float startX, float startZ, float endX, float endZ)
        {
            // The crossing predicate excludes horizontal edges. Preserve the sign of
            // the denominator: reversing a polygon's winding must not change its area.
            return (startZ > pointZ) != (endZ > pointZ) &&
                pointX < (endX - startX) * (pointZ - startZ) / (endZ - startZ) + startX;
        }
    }
}
