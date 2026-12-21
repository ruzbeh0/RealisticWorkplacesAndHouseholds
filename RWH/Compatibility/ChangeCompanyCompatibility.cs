using Game.Modding;
using Game.SceneFlow;
using RealisticWorkplacesAndHouseholds.Components;
using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Entities;

namespace RealisticWorkplacesAndHouseholds.Compatibility
{
    // Optional integration: the component lives on an individual company, not its prefab.
    // Its presence transfers capacity ownership; Change Company applies the actual value.
    public static class ChangeCompanyCompatibility
    {
        private static readonly Dictionary<Assembly, Type> s_OverrideTypes = new Dictionary<Assembly, Type>();

        public static bool TryGetOverrideComponent(out ComponentType componentType)
        {
            // Even when absent, provide a valid read-only handle for scheduled jobs.
            componentType = ComponentType.ReadOnly<RealisticWorkplaceData>();
            var modManager = GameManager.instance?.modManager;
            if (modManager == null)
                return false;

            // An assembly and serialized components may remain after mod disposal.
            // Only a successfully loaded mod can own those companies' capacities.
            foreach (var mod in modManager)
            {
                if (mod == null || mod.state != ModManager.ModInfo.State.Loaded || mod.asset?.assembly == null)
                    continue;

                var assembly = mod.asset.assembly;
                if (!s_OverrideTypes.TryGetValue(assembly, out var type))
                {
                    // Loaded mods have already registered their complete component types.
                    // Cache by assembly identity so a disposed older build cannot hide
                    // a different, active build or prevent late optional-mod loading.
                    type = assembly.GetName().Name == "ChangeCompany"
                        ? assembly.GetType("ChangeCompany.WorkplacesOverride", false)
                        : null;
                    if (type != null && (!type.IsValueType || !typeof(IComponentData).IsAssignableFrom(type)))
                        type = null;
                    s_OverrideTypes.Add(assembly, type);
                }
                if (type != null)
                {
                    componentType = ComponentType.ReadOnly(type);
                    return true;
                }
            }
            return false;
        }
    }
}
