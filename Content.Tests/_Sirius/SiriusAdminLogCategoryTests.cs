using System;
using System.Linq;
using Content.Client._Misfits.Administration.UI.Logs;
using Content.Shared.Database;
using NUnit.Framework;

namespace Content.Tests._Sirius;

// #Sirius Add: duplicate LogType entries used to crash the admin logs UI on first open.
public sealed class SiriusAdminLogCategoryTests
{
    [Test]
    public void EveryLogTypeHasExactlyOneCategory()
    {
        var assigned = LogTypeCategories.AllCategories
            .SelectMany(category => LogTypeCategories.GetTypesForCategory(category))
            .ToList();

        Assert.That(assigned, Is.Unique);
        Assert.That(assigned, Is.EquivalentTo(Enum.GetValues<LogType>().Where(type => type != LogType.Unknown)));
        Assert.That(LogTypeCategories.GetCategory(LogType.AdminAudit), Is.EqualTo("Admin"));
    }
}
