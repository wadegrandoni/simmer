namespace Simmer.Core.Speech;

public record VoiceProfile
{
    public required string Name { get; init; }
    public string? VoiceName { get; init; }
    public int Rate { get; init; } = 0;
    public int Volume { get; init; } = 100;

    public static VoiceProfile Starter => new()
    {
        Name = "Starter",
        Rate = 1,
        Volume = 100
    };

    public static VoiceProfile FinishController => new()
    {
        Name = "FinishController",
        Rate = 0,
        Volume = 100
    };

    public static VoiceProfile Interval => new()
    {
        Name = "Interval",
        Rate = 0,
        Volume = 90
    };

    public static VoiceProfile Jury => new()
    {
        Name = "Jury",
        Rate = -1,
        Volume = 100
    };
}
