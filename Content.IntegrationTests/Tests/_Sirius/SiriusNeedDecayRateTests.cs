// #Sirius Add: need decay is slowed in prototypes, not by mutating thresholds in code.
using Content.Shared.Nutrition.Components;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SiriusNeedDecayRateTests
{
    [Test]
    public async Task SpeciesHaveScaledNeedDecay()
    {
        var expected = new (string Id, float Hunger, float Thirst)[]
        {
            ("MobHuman", 0.0064f, 0.08f),
            ("MobArachnid", 0.01f, 0.08f),
            ("MobDiona", 0.00664f, 0.00664f),
            ("MobTajaran", 0.01666666666f, 0.08f),
            ("MobVulpkanin", 0.01666666666f, 0.08f),
            ("MobChitinid", 0.03736f, 0.08f),
            ("N14BaseMobSuperMutant", 0.0192f, 0.12f),
            ("N14MobNightkinPlayer", 0.0096f, 0.12f),
        };

        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;

        await server.WaitAssertion(() =>
        {
            var prototypes = server.ResolveDependency<IPrototypeManager>();

            foreach (var (prototypeId, expectedHunger, expectedThirst) in expected)
            {
                var prototype = prototypes.Index<EntityPrototype>(prototypeId);

                Assert.That(prototype.Components.TryGetValue("Hunger", out var hungerData), Is.True,
                    $"{prototypeId}: Hunger component missing");
                Assert.That(prototype.Components.TryGetValue("Thirst", out var thirstData), Is.True,
                    $"{prototypeId}: Thirst component missing");

                var hunger = (HungerComponent) hungerData.Component;
                var thirst = (ThirstComponent) thirstData.Component;

                Assert.Multiple(() =>
                {
                    Assert.That(hunger.BaseDecayRate, Is.EqualTo(expectedHunger).Within(0.0000001f),
                        $"{prototypeId}: hunger baseDecayRate");
                    Assert.That(thirst.BaseDecayRate, Is.EqualTo(expectedThirst).Within(0.0000001f),
                        $"{prototypeId}: thirst baseDecayRate");
                });
            }
        });

        await pair.CleanReturnAsync();
    }
}
