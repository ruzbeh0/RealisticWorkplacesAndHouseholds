using System;
using Unity.Entities;

namespace RealisticWorkplacesAndHouseholds
{
    // Change Company lets players pin a company's workplaces. RWH leaves those companies to it,
    // like ABC overrides; otherwise both mods rewrite WorkProvider.m_MaxWorkers every tick.
    internal static class ChangeCompanyCompat
    {
        // Mods load one by one, so call this again after loading completes.
        public static ComponentType[] Exclusions()
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType("ChangeCompany.WorkplacesOverride", false);
                if (type != null)
                    return [ComponentType.Exclude(type)];
            }
            return [];
        }
    }
}
