namespace StreamCircle.App.Domain.Enums;

public enum EventPlan
{
    Starter   = 0,   // 200 files
    Pro       = 1,   // 1 000 files
    Unlimited = 2,   // no cap
    EventPass = 3,   // single one-time event payment, 500 files
}

public static class EventPlanExtensions
{
    /// <summary>Returns the maximum file count for the plan. 0 means no limit.</summary>
    public static int GetFileLimit(this EventPlan plan) => plan switch
    {
        EventPlan.Starter   => 200,
        EventPlan.Pro       => 1_000,
        EventPlan.Unlimited => 0,
        EventPlan.EventPass => 500,
        _                   => 0,
    };
}
