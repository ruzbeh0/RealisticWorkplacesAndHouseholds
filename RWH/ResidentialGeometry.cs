using System;
using Colossal.Mathematics;
using Game.Prefabs;
using Game.Rendering;
using Unity.Entities;
using Unity.Mathematics;

namespace RealisticWorkplacesAndHouseholds
{
    public static class ResidentialGeometry
    {
        public static Bounds3 GetTransformedBounds(DynamicBuffer<SubMesh> meshes, ComponentLookup<MeshData> meshData, out bool hasTransform)
        {
            var bounds = new Bounds3(0, 0);
            hasTransform = false;
            foreach (var sub in meshes)
            {
                var mesh = meshData[sub.m_SubMesh];
                if ((mesh.m_State & MeshFlags.Base) != MeshFlags.Base ||
                    (mesh.m_DecalLayer & DecalLayers.Buildings) != DecalLayers.Buildings)
                    continue;
                hasTransform |= math.lengthsq(sub.m_Position) > 0.00000001f ||
                    math.lengthsq(sub.m_Rotation.value.xyz) > 0.00000001f;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new float3(
                        (corner & 1) == 0 ? mesh.m_Bounds.min.x : mesh.m_Bounds.max.x,
                        (corner & 2) == 0 ? mesh.m_Bounds.min.y : mesh.m_Bounds.max.y,
                        (corner & 4) == 0 ? mesh.m_Bounds.min.z : mesh.m_Bounds.max.z);
                    point = math.rotate(sub.m_Rotation, point) + sub.m_Position;
                    bounds.min = math.min(bounds.min, point);
                    bounds.max = math.max(bounds.max, point);
                }
            }
            return bounds;
        }

        public static float3 ClipToLot(Bounds3 rawBounds, Bounds3 transformedBounds, int2 lotSize, bool hasTransform)
        {
            var size = BuildingUtils.GetBuildingSize(rawBounds);
            var lotMeters = (float2)lotSize * 8f;
            var transformedSize = BuildingUtils.GetBuildingSize(transformedBounds);
            // Keep raw true-extent floor area. A rotated AABB would inflate diagonal
            // buildings; it is used only to check whether clipping is necessary.
            if (hasTransform && transformedSize.x <= lotMeters.x + 0.01f &&
                transformedSize.z <= lotMeters.y + 0.01f)
                return size;
            size.xz = math.min(size.xz, lotMeters);
            return size;
        }

        public static float LimitFootprint(float rawFactor, int maximumReductionPercent)
        {
            // Defensive for callers supplying a factor directly; the prefab builder
            // also bounds its cached factor for every building category.
            return FootprintGeometry.LimitReduction(rawFactor, maximumReductionPercent);
        }

        public static bool ShouldRecalculate(bool singleFamily, int currentCapacity, bool protectSingleFamilyCapacity, bool hasCommercial)
        {
            return !singleFamily || currentCapacity > 1 || !protectSingleFamilyCapacity || hasCommercial;
        }
    }
}
