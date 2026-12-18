namespace Luchi.DesktopPet.Tests;

public class MotionPolicyTests
{
    [Fact]
    public void EffectsRequireAllFourConditions()
    {
        for (int bits = 0; bits < 16; bits++)
            Assert.Equal(bits == 3, MotionPolicy.IsActive((bits & 1) != 0, (bits & 2) != 0,
                (bits & 4) != 0, (bits & 8) != 0));
    }

    [Fact]
    public void BreathingNeverCompetesWithWalkingDragFallOrClick()
    {
        foreach (var state in Enum.GetValues<PetState>())
        foreach (var kind in Enum.GetValues<InteractionKind>())
        foreach (bool resting in new[] { false, true })
        {
            var period = MotionPolicy.Breathing(state, kind, resting);
            if (state == PetState.Sleeping)
                Assert.Equal(TimeSpan.FromSeconds(6), period);
            else if (state is PetState.Idle or PetState.Reading ||
                (state == PetState.Interacting && kind == InteractionKind.IdleAction && resting))
                Assert.Equal(TimeSpan.FromSeconds(4), period);
            else
                Assert.Null(period);
        }
    }
}
