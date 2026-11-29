// #Sirius Add: Strength melee damage is linear (-2.5/+3 per point) and doubled for supermutants.
using Content.Shared._Misfits.Special;
using Content.Shared._Misfits.Special.Prototypes;
using NUnit.Framework;

namespace Content.Tests._Sirius;

public sealed class SiriusStrengthDamageTests
{
    private static readonly SpecialTuningPrototype Tuning = new();

    [TestCase(1, 0.9f, 0.8f)]
    [TestCase(4, 0.975f, 0.95f)]
    [TestCase(5, 1f, 1f)]
    [TestCase(6, 1.03f, 1.06f)]
    [TestCase(10, 1.15f, 1.3f)]
    public void MeleeDamageUsesLinearStrengthCurve(
        int strength,
        float expectedMultiplier,
        float expectedSuperMutantMultiplier)
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                SharedSpecialSystem.GetStrengthMeleeDamageMultiplier(strength, Tuning),
                Is.EqualTo(expectedMultiplier).Within(0.0001f),
                $"Strength {strength}");
            Assert.That(
                SharedSpecialSystem.GetStrengthMeleeDamageMultiplier(strength, Tuning, superMutant: true),
                Is.EqualTo(expectedSuperMutantMultiplier).Within(0.0001f),
                $"Super mutant strength {strength}");
        });
    }
}
