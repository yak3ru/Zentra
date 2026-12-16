
using Zentra.Web.Models;

namespace Zentra.Web.ViewModels;

public record Metric(
    string Label,
    string Value,
    string Note,
    string Icon = "◷"
);

public record QuickAction(
    string Label,
    string Description,
    string Url,
    string Icon = "→"
);

public record Cell(
    string Text,
    string? Url = null,
    string? Status = null
)
{
    public bool IsOverdue { get; init; }
}

public record Column(string Label);

public record SelectOption(string Value, string Label);

public record Filter(
    string Name,
    string Label,
    string Value,
    IReadOnlyList<SelectOption>? Options = null,
    string InputType = "text"
);

public class TablePage
{
    public string Title { get; set; } = "";

    public string Subtitle { get; set; } = "";

    public string? AddLabel { get; set; }

    public string? AddUrl { get; set; }

    public string? FormUrl { get; set; }

    public bool Ajax { get; set; }

    public List<Filter> Filters { get; set; } = [];

    public string[] Headers { get; set; } = [];

    public List<Cell[]> Rows { get; set; } = [];

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 8;

    public int Total { get; set; }

    public int Pages =>
        Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
}

public record InfoField(string Label, string? Value);

public record FormField(
    string Name,
    string Label,
    string? Value = null,
    string Type = "text",
    bool Required = false,
    int? MaxLength = null,
    IReadOnlyList<SelectOption>? Options = null,
    string? Hint = null,
    string? Min = null,
    string? Max = null,
    string? Step = null
);

public class FormPage
{
    public string Title { get; set; } = "";

    public string Subtitle { get; set; } = "";

    public string PostUrl { get; set; } = "";

    public string BackUrl { get; set; } = "";

    public string Submit { get; set; } = "Save changes";

    public string? Confirm { get; set; }

    public List<FormField> Fields { get; set; } = [];

    public List<InfoField> Notes { get; set; } = [];
}

public record PostAction(
    string Label,
    string Url,
    string Confirm,
    string Css = "secondary"
);

public class DetailPage
{
    public string Title { get; set; } = "";

    public string Subtitle { get; set; } = "";

    public string BackUrl { get; set; } = "";

    public string? Status { get; set; }

    public List<InfoField> Fields { get; set; } = [];

    public List<QuickAction> Links { get; set; } = [];

    public List<PostAction> Actions { get; set; } = [];

    public List<InfoField> Notes { get; set; } = [];
}

public class DashboardPage
{
    public string Title { get; set; } = "";

    public string Subtitle { get; set; } = "";

    public List<Metric> Metrics { get; set; } = [];

    public List<QuickAction> QuickActions { get; set; } = [];

    public string TableTitle { get; set; } = "Recent requests";

    public TablePage Table { get; set; } = new();

    public string? TableLink { get; set; }
}

public class RequestEditor
{
    public RequestForm Form { get; set; } = new();

    public Employee Employee { get; set; } = null!;

    public List<LeaveType> Types { get; set; } = [];

    public List<LeaveBalance> Balances { get; set; } = [];
}

public record RequestDetails(
    WorkforceRequest Request,
    LeaveBalance? Balance,
    bool CanEdit,
    bool CanReview
);

public class BalancePage
{
    public TablePage Table { get; set; } = new();

    public List<Metric> Metrics { get; set; } = [];

    public int Year { get; set; }
}

public class ReportPage
{
    public int Year { get; set; }

    public string Scope { get; set; } = "";

    public List<Metric> Metrics { get; set; } = [];

    public TablePage Table { get; set; } = new();

    public List<Metric> Statuses { get; set; } = [];

    public bool AIEnabled { get; set; }
}
