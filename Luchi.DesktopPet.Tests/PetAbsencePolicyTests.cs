namespace Luchi.DesktopPet.Tests;

public class PetAbsencePolicyTests
{
    [Fact]
    public void OneReminderPerVisitAndReturningSurvivesReminder()
    {
        var absence = new PetAbsencePolicy(100);
        long due = 100 + PetAbsencePolicy.DelayMs;
        Assert.False(absence.TryRemind(due - 1));
        Assert.True(absence.TryRemind(due));
        Assert.Null(absence.Remaining(due + 1));
        Assert.False(absence.TryRemind(due + 2));
        Assert.True(absence.Interacted(due + 3));
        Assert.False(absence.Interacted(due + 4));
        Assert.Equal(PetAbsencePolicy.DelayMs, absence.Remaining(due + 4));
    }
}
