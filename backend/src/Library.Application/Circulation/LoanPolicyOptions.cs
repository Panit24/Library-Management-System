namespace Library.Application.Circulation;

/// <summary>Library lending rules (assumption A6). Configurable per deployment via the "LoanPolicy" section.</summary>
public sealed class LoanPolicyOptions
{
    public const string SectionName = "LoanPolicy";

    public int LoanPeriodDays { get; set; } = 14;

    public int MaxActiveLoansPerUser { get; set; } = 5;
}
