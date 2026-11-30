using AwesomeAssertions;

namespace VirtualDevices.App.SessionTests;

internal static class AsyncWait
{
    public static async Task UntilAsync(Func<bool> condition, string because, int timeoutMs = 8000, int pollMs = 10)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(pollMs);
        }

        condition().Should().BeTrue(because);
    }

    public static async Task<bool> HoldsWithinAsync(Func<bool> condition, int timeoutMs, int pollMs = 10)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return true;
            }

            await Task.Delay(pollMs);
        }

        return condition();
    }
}
