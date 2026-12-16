using Simmer.Core.Scenarios;

namespace Simmer.Core.Parrot.Types;

/// <summary>
/// Types of operator radio calls that can be evaluated.
/// </summary>
public enum ParrotType
{
    /// <summary>
    /// Start call: "X on, Y in" - confirms racer started and next racer ready.
    /// </summary>
    StartCall,

    /// <summary>
    /// Finish sight call: "sight X" - visual confirmation of approaching racer.
    /// </summary>
    FinishSight,

    /// <summary>
    /// Finish cross call: "cross X" or "finish X" - confirms racer crossed finish.
    /// </summary>
    FinishCross,

    /// <summary>
    /// Jury radio call: communication with Jury requiring PTT.
    /// </summary>
    JuryRadio,

    /// <summary>
    /// Jury announcement where operator should NOT respond.
    /// Used for DSQ announcements - responding is a failure.
    /// </summary>
    JuryNoResponse,

    /// <summary>
    /// False start inquiry - operator says "Starter report last skier started".
    /// </summary>
    FalseStartInquiry,

    /// <summary>
    /// False finish inquiry - operator says "Finisher report last skier finished".
    /// </summary>
    FalseFinishInquiry,

    /// <summary>
    /// Provisional start confirmation - operator confirms DNS racer starting provisionally.
    /// Expected response: "Timing confirm [bib] provisional start in gate"
    /// </summary>
    ProvisionalStartConfirm,

    /// <summary>
    /// Hand time request for start - operator repeats back the time of day when the last racer started.
    /// Expected response: Numbers matching bib, minutes, seconds, hundredths.
    /// </summary>
    HandTimeStart,

    /// <summary>
    /// Hand time request for finish - operator repeats back the time of day when the last racer finished.
    /// Expected response: Numbers matching bib, minutes, seconds, hundredths.
    /// </summary>
    HandTimeFinish,

    /// <summary>
    /// Re-run confirmation - operator confirms racer granted provisional re-run.
    /// Expected response: "Timing confirms {bib} to be granted provisional re-run"
    /// </summary>
    ReRunConfirm,

    /// <summary>
    /// Provisional re-run start confirmation - operator confirms re-run racer starting provisionally.
    /// Expected response: "Timing confirms {bib} provisional re-run in gate"
    /// </summary>
    ProvisionalReRunStartConfirm
}

/// <summary>
/// Extension methods for ParrotType.
/// </summary>
public static class ParrotTypeExtensions
{
    /// <summary>
    /// Gets the default operator channel for a call type.
    /// </summary>
    public static OperatorChannel GetDefaultChannel(this ParrotType type)
    {
        return type switch
        {
            ParrotType.JuryRadio => OperatorChannel.JuryRadio,
            ParrotType.ProvisionalStartConfirm => OperatorChannel.JuryRadio,
            ParrotType.ReRunConfirm => OperatorChannel.JuryRadio,
            ParrotType.ProvisionalReRunStartConfirm => OperatorChannel.JuryRadio,
            _ => OperatorChannel.NormalMic
        };
    }

    /// <summary>
    /// Gets whether this call type requires PTT by default.
    /// </summary>
    public static bool RequiresPttByDefault(this ParrotType type)
    {
        return type == ParrotType.JuryRadio
            || type == ParrotType.ProvisionalStartConfirm
            || type == ParrotType.ReRunConfirm
            || type == ParrotType.ProvisionalReRunStartConfirm;
    }
}
