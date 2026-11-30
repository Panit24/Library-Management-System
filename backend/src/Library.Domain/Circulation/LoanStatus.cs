namespace Library.Domain.Circulation;

/// <summary>
/// Persisted loan state. "Overdue" is intentionally NOT stored: it is derived from
/// <c>Active &amp;&amp; DueAt &lt; now</c>, so it can never be stale and needs no background job.
/// </summary>
public enum LoanStatus
{
    Active,
    Returned,
}
