using System.Collections.Generic;
using System.Linq;
using Content.Shared.Preferences;
using Content.Shared.Roles;

namespace Content.Shared._Sirius.Preferences;

/// <summary>
/// #Sirius Add: единая карта миграции удалённых ролей супермутантов.
/// Старые ID приходят из БД (приоритеты, лодауты, таймеры, вайтлисты) и с карт.
/// </summary>
public static class SiriusJobMigration
{
    private static readonly Dictionary<string, string> RemovedJobs = new()
    {
        ["SuperMutant"] = "Wastelander",
        ["Nightkin"] = "Wastelander",
        ["SuperMutantGladiator"] = "N14LegionGladiator",
        ["SuperMutantRanger"] = "Wastelander",
        ["SuperMutantTrooper"] = "Wastelander",
        ["SuperMutantNCRRanger"] = "NCRRangerStandard",
        ["SuperMutantNCRTrooper"] = "NCRSoldier",
        ["SuperMutantTribal"] = "Tribal",
        ["SuperMutantFollowerDoctor"] = "FollowerDoctor",
        ["SuperMutantEnclave"] = "EnclaveEnlisted",
    };

    /// <summary>
    /// Старые ID, которые мигрируют в указанную роль. Используется при чтении ВЛ из БД,
    /// чтобы старые записи продолжали действовать без перезаписи таблицы.
    /// </summary>
    public static IEnumerable<string> LegacyIdsFor(string jobId)
        => RemovedJobs.Where(p => p.Value == jobId).Select(p => p.Key).Prepend(jobId).Distinct();

    // #Sirius Change: миграция ID до валидации профиля, иначе EnsureValid просто выбросит старые роли.
    public static string MigrateJobId(string jobId)
        => RemovedJobs.TryGetValue(jobId, out var migrated) ? migrated : jobId;

    public static HumanoidCharacterProfile MigrateProfile(HumanoidCharacterProfile profile)
    {
        // #Sirius Fix: после слияния старых и новых ID возможны дубликаты —
        // оставляем максимальный приоритет, иначе Dictionary в WithJobPriorities упадёт.
        var priorities = profile.JobPriorities
            .Select(p => new KeyValuePair<string, JobPriority>(MigrateJobId(p.Key), p.Value))
            .GroupBy(p => p.Key)
            .Select(g => new KeyValuePair<string, JobPriority>(g.Key, g.Max(p => p.Value)))
            .ToList();

        profile = profile.WithJobPriorities(priorities);

        foreach (var loadout in profile.LoadoutPreferences.ToList())
        {
            var migratedJob = MigrateJobId(loadout.JobName);
            if (migratedJob == loadout.JobName)
                continue;

            profile = profile.WithLoadoutPreference(
                loadout.LoadoutName, false,
                loadout.CustomName, loadout.CustomDescription,
                loadout.CustomColorTint, loadout.CustomHeirloom,
                loadout.JobName);

            profile = profile.WithLoadoutPreference(
                loadout.LoadoutName, loadout.Selected,
                loadout.CustomName, loadout.CustomDescription,
                loadout.CustomColorTint, loadout.CustomHeirloom,
                migratedJob);
        }

        return profile;
    }
}
