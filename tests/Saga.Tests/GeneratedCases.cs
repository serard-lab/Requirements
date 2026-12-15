using System.Reflection;
using Saga.CSharp;

namespace Saga.Tests;

internal sealed record Scenario(string Order, string Foreign, int Repeats, IEvent[] Noise);

public static class GeneratedCases
{
    public const int Seed = 1729;

    // Pass the same deterministic corpus to each test, including when running mutants.
    public static IEnumerable<Action> For(MethodInfo test, bool fuzz)
    {
        var run = test.CreateDelegate<Action<OrderSagaRetryTests>>();
        foreach (var input in fuzz ? Fuzz() : Properties())
            yield return () => run(new OrderSagaRetryTests { Input = input });
    }

    private static IEnumerable<Scenario> Properties()
    {
        // Duplicates, foreign rejections and stale attempts must be inert for every burst length.
        foreach (var order in new[] { "A", "a", "0", "é" })
            for (var repeats = 0; repeats < 32; repeats++)
                yield return new(order, order + "0", repeats, []);
    }

    private static IEnumerable<Scenario> Fuzz()
    {
        var random = new Random(Seed);
        string[] ids = ["", " ", "\0", "e\u0301", "🚀", new string('x', 1024)];
        int[] attempts = [int.MinValue, -1, 0, 1, 2, int.MaxValue];
        for (var trial = 0; trial < 256; trial++)
        {
            var order = trial % 2 == 0 ? ids[random.Next(ids.Length)] : random.NextInt64().ToString();
            var foreign = order + "\0";
            var noise = new IEvent[random.Next(1, 17)];
            for (var i = 0; i < noise.Length; i++)
            {
                var key = ids[random.Next(ids.Length)];
                noise[i] = random.Next(5) switch
                {
                    0 => new OrderPlaced(foreign, key),
                    1 => new StockReserved(foreign, key),
                    2 => new StockReleased(foreign),
                    3 => new PaymentRejected(foreign, key, attempts[random.Next(attempts.Length)]),
                    _ => new PaymentRejected(order, key, random.Next(2) == 0 ? int.MinValue : int.MaxValue)
                };
            }
            yield return new(order, foreign, random.Next(1, 8), noise);
        }
    }
}
