namespace Luchi.DesktopPet;

internal static class MotionSettings
{
    internal const double BreathDepth = 0.008;
    internal const int BreathFramesPerSecond = 12;
    internal static readonly TimeSpan BreathPeriod = TimeSpan.FromSeconds(4);
    internal static readonly TimeSpan SleepPeriod = TimeSpan.FromSeconds(6);
    internal static readonly TimeSpan PoseFade = TimeSpan.FromMilliseconds(100);
    internal const double HeadShiftDip = 30;
    internal const double LowPoseFadeSpan = 0.62;
    internal const double BubbleStart = 0.96, BubblePeak = 1.02;
    internal static readonly TimeSpan BubbleRise = TimeSpan.FromMilliseconds(95);
    internal static readonly TimeSpan BubbleSettle = TimeSpan.FromMilliseconds(150);
    internal static readonly TimeSpan BubbleFade = TimeSpan.FromMilliseconds(90);
    internal const double SwingLimit = 3;
    internal const double SwingSpeed = 900; // DIP/s
    internal const double SwingFrequency = 16; // rad/s
    internal const double SwingDamping = 0.67;
    internal const int SwingReleaseMs = 180;
    internal const int MaxParticles = 6;
    internal const int MaxSleepMarks = 3;
    internal const int ParticleFramesPerSecond = 24;
    internal const double SleepRise = 8;
    internal const int SleepDriftMs = 3000;
    internal const double StepCompression = 0.004, StepRebound = 0.001;
    internal const int StepDownMs = 40, StepUpMs = 85, StepEndMs = 120;
    internal const double TurnCompression = 0.02;
    internal const int TurnInMs = 75, TurnEndMs = 180;
}

internal static class MotionPolicy
{
    internal static bool IsActive(bool enabled, bool visible, bool locked, bool fullscreen) =>
        enabled && visible && !locked && !fullscreen;

    internal static TimeSpan? Breathing(PetState state, InteractionKind interaction, bool resting) =>
        state switch
        {
            PetState.Sleeping => MotionSettings.SleepPeriod,
            PetState.Idle or PetState.Reading => MotionSettings.BreathPeriod,
            PetState.Interacting when interaction == InteractionKind.IdleAction && resting
                => MotionSettings.BreathPeriod,
            _ => null
        };
}
