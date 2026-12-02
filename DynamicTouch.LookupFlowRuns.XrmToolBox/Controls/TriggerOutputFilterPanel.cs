using System.Drawing;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace DynamicTouch.LookupFlowRuns.XrmToolBox;

internal sealed class TriggerOutputFilterPanel : UserControl
{
    private readonly TextBox _fieldSearch = new() { Dock = DockStyle.Fill };
    private readonly ListBox _attribute = new()
    {
        Dock = DockStyle.Fill,
        Height = 145,
        IntegralHeight = false,
        HorizontalScrollbar = true,
        DisplayMember = nameof(TriggerOutputAttribute.Label)
    };
    private readonly Label _fieldPath = new() { AutoSize = true, MaximumSize = new Size(260, 0) };
    private IReadOnlyList<TriggerOutputAttribute> _fields = [];
    private readonly ComboBox _operator = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _value = new() { Dock = DockStyle.Fill };
    private readonly Button _add = new() { Text = "Add filter", AutoSize = true };
    private readonly ListBox _filters = new() { Dock = DockStyle.Fill, Height = 96, HorizontalScrollbar = true };
    private readonly Button _remove = new() { Text = "Remove selected", AutoSize = true };
    private readonly Button _clear = new() { Text = "Clear all", AutoSize = true };
    private readonly Label _status = new() { Dock = DockStyle.Fill, AutoSize = true };
    private readonly List<(TriggerOutputAttribute Attribute, bool Exact, string Value)> _conditions = [];

    public event EventHandler? FiltersChanged;

    public TriggerOutputFilterPanel()
    {
        Dock = DockStyle.Fill;
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            ColumnCount = 1,
            Padding = new Padding(12, 4, 8, 8)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(layout, new Label { Text = "Filter by trigger output", AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
        AddRow(layout, _status);
        AddRow(layout, new Label { Text = "Find a field", AutoSize = true });
        AddRow(layout, _fieldSearch);
        AddRow(layout, _attribute);
        AddRow(layout, _fieldPath);
        AddRow(layout, new Label { Text = "Match rule", AutoSize = true });
        AddRow(layout, _operator);
        AddRow(layout, new Label { Text = "Search value", AutoSize = true });
        AddRow(layout, _value);
        AddRow(layout, _add);
        AddRow(layout, new Label { Text = "Runs must match all filters", AutoSize = true });
        AddRow(layout, _filters);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        actions.Controls.Add(_remove);
        actions.Controls.Add(_clear);
        AddRow(layout, actions);
        Controls.Add(layout);

        _operator.Items.AddRange(["Contains", "Equals"]);
        _operator.SelectedIndex = 0;
        _attribute.SelectedIndexChanged += (_, _) =>
        {
            _fieldPath.Text = (_attribute.SelectedItem as TriggerOutputAttribute)?.Path ?? string.Empty;
            UpdateButtons();
        };
        _fieldSearch.TextChanged += (_, _) => ShowMatchingFields();
        _value.TextChanged += (_, _) => UpdateButtons();
        _filters.SelectedIndexChanged += (_, _) => UpdateButtons();
        _add.Click += (_, _) => AddFilter();
        _remove.Click += (_, _) => RemoveSelectedFilter();
        _clear.Click += (_, _) =>
        {
            _conditions.Clear();
            _filters.Items.Clear();
            NotifyFiltersChanged();
        };
        Reset();
    }

    public bool HasFilters => _conditions.Count > 0;

    public void Reset()
    {
        _conditions.Clear();
        _filters.Items.Clear();
        _fields = [];
        _fieldSearch.Clear();
        _attribute.Items.Clear();
        _fieldPath.Text = string.Empty;
        _value.Clear();
        _status.Text = string.Empty;
        UpdateButtons();
    }

    public void SetAttributes(IReadOnlyList<TriggerOutputAttribute> attributes, int unavailable)
    {
        _fields = attributes;
        ShowMatchingFields();
        _status.Text = _fields.Count == 0
            ? "No filterable trigger output fields found."
            : $"{_fields.Count} fields available.";
        if (unavailable > 0)
        {
            _status.Text += $" Trigger output unavailable for {unavailable} runs.";
        }
        UpdateButtons();
    }

    public bool Matches(IReadOnlyDictionary<TriggerOutputAttribute, List<string>> attributes) =>
        _conditions.All(condition =>
            attributes.TryGetValue(condition.Attribute, out var values) &&
            values.Any(value => condition.Exact
                ? value.Equals(condition.Value, StringComparison.OrdinalIgnoreCase)
                : value.IndexOf(condition.Value, StringComparison.OrdinalIgnoreCase) >= 0));

    public static Dictionary<TriggerOutputAttribute, List<string>> ReadAttributes(JsonElement body, string? group = null)
    {
        var attributes = new Dictionary<TriggerOutputAttribute, List<string>>();
        ReadValues(body, group is null ? "$" : "$." + group, group ?? string.Empty, attributes);
        return attributes;
    }

    private static void ReadValues(
        JsonElement element, string path, string label, Dictionary<TriggerOutputAttribute, List<string>> attributes)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    var propertyLabel = DisplayLabel(property.Name);
                    ReadValues(property.Value,
                        path + $"[{JsonSerializer.Serialize(property.Name)}]",
                        label.Length == 0 ? propertyLabel : label + " › " + propertyLabel,
                        attributes);
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    ReadValues(item, path + "[*]", label.Length == 0 ? "Items" : label + " (list)", attributes);
                }
                break;
            case JsonValueKind.String:
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
                var attribute = new TriggerOutputAttribute(path, label.Length == 0 ? "Output value" : label);
                if (!attributes.TryGetValue(attribute, out var values))
                {
                    values = [];
                    attributes.Add(attribute, values);
                }
                values.Add(element.ValueKind == JsonValueKind.String ? element.GetString()! : element.GetRawText());
                break;
        }
    }

    private static string DisplayLabel(string name)
    {
        var commonLabel = name.ToLowerInvariant() switch
        {
            "firstname" => "First name",
            "lastname" => "Last name",
            "fullname" => "Full name",
            "createdon" => "Created on",
            "modifiedon" => "Modified on",
            "domainname" => "Domain name",
            "accessmode" => "Access mode",
            "address1_line1" => "Address 1 line 1",
            "address1_line2" => "Address 1 line 2",
            "address1_postalcode" => "Address 1 postal code",
            _ => null
        };
        if (commonLabel is not null)
        {
            return commonLabel;
        }

        var label = Regex.Replace(name.Replace('_', ' ').Replace('-', ' '),
            @"(?<=[a-z])(?=[A-Z0-9])|(?<=[0-9])(?=[a-zA-Z])", " ").Trim();
        return label.Length == 0 ? name : char.ToUpperInvariant(label[0]) + label.Substring(1);
    }

    private void ShowMatchingFields()
    {
        var selected = _attribute.SelectedItem as TriggerOutputAttribute;
        var query = _fieldSearch.Text.Trim();
        var matches = _fields.Where(field =>
            field.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
            field.Path.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        _attribute.BeginUpdate();
        try
        {
            _attribute.Items.Clear();
            _attribute.Items.AddRange(matches);
            _attribute.SelectedIndex = selected is not null
                ? Array.IndexOf(matches, selected)
                : -1;
        }
        finally
        {
            _attribute.EndUpdate();
        }
        UpdateButtons();
    }

    private static void AddRow(TableLayoutPanel layout, Control control)
    {
        var row = layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(control, 0, row);
    }

    private void AddFilter()
    {
        if (_attribute.SelectedItem is not TriggerOutputAttribute attribute)
        {
            return;
        }

        var value = _value.Text.Trim();
        var exact = _operator.SelectedIndex == 1;
        _conditions.Add((attribute, exact, value));
        _filters.Items.Add($"{attribute.Label} {(exact ? "equals" : "contains")} {value}");
        NotifyFiltersChanged();
    }

    private void RemoveSelectedFilter()
    {
        var index = _filters.SelectedIndex;
        if (index >= 0)
        {
            _conditions.RemoveAt(index);
            _filters.Items.RemoveAt(index);
            NotifyFiltersChanged();
        }
    }

    private void NotifyFiltersChanged()
    {
        UpdateButtons();
        FiltersChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateButtons()
    {
        _add.Enabled = _attribute.SelectedIndex >= 0 && !string.IsNullOrWhiteSpace(_value.Text);
        _fieldSearch.Enabled = _fields.Count > 0;
        _attribute.Enabled = _attribute.Items.Count > 0;
        _operator.Enabled = _value.Enabled = _attribute.SelectedIndex >= 0;
        _remove.Enabled = _filters.SelectedIndex >= 0;
        _clear.Enabled = HasFilters;
    }
}
