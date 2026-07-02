namespace PortHawk.ViewModels;

/// <summary>Which state a results list is in, driving the <c>ResultsView</c> display.</summary>
public enum ResultsState
{
    /// <summary>No search run yet — show a prompt.</summary>
    Idle,
    /// <summary>A search is in progress — show a spinner.</summary>
    Loading,
    /// <summary>Search returned rows.</summary>
    Results,
    /// <summary>Search completed with no matches.</summary>
    Empty,
}
