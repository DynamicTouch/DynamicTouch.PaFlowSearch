using Microsoft.Identity.Client;
using McTools.Xrm.Connection;
using IOrganizationService = Microsoft.Xrm.Sdk.IOrganizationService;
using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Drawing;
using System.Windows.Forms;
using XrmToolBox.Extensibility;
using XrmToolBox.Extensibility.Args;

namespace DynamicTouch.PaFlowSearch.XrmToolBox;

public sealed class PaFlowSearchControl : PluginControlBase
{
    private readonly ComboBox _flowPicker = new()
    {
        Dock = DockStyle.Fill,
        DropDownStyle = ComboBoxStyle.DropDownList,
        DisplayMember = nameof(DataverseCloudFlow.Name)
    };

    private readonly ComboBox _flowKind = new()
    {
        Dock = DockStyle.Fill,
        DropDownStyle = ComboBoxStyle.DropDownList
    };
    private IReadOnlyList<(DataverseCloudFlow Flow, CloudFlowTriggerKind Kind)> _flows = [];

    private const int FilterPanelWidth = 305;
    private readonly TriggerOutputFilterPanel _filterPanel = new() { Visible = false };
    private readonly ColumnStyle _filterColumn = new(SizeType.Absolute, 0);

    private readonly DateTimePicker _fromDate;

    private readonly DateTimePicker _toDate;

    private readonly Label _fromLabel = new()
    {
        Text = "From (local time)",
        AutoSize = true,
        Margin = new Padding(0, 7, 4, 0)
    };

    private readonly Label _toLabel = new()
    {
        Text = "To (local time)",
        AutoSize = true,
        Margin = new Padding(0, 7, 4, 0)
    };

    private readonly ToolStripButton _signIn = new("Sign in to Power Automate");
    private readonly ToolStripButton _searchRuns = new("Search runs");

    private readonly DataGridView _runsGrid = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        Visible = false,
        AutoGenerateColumns = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };

    private readonly ProgressBar _progressBar = new()
    {
        Dock = DockStyle.Fill,
        Style = ProgressBarStyle.Marquee,
        MarqueeAnimationSpeed = 30,
        Visible = false,
        Height = 18
    };

    private readonly Label _status = new()
    {
        Dock = DockStyle.Fill,
        AutoSize = true,
        Padding = new Padding(4)
    };

    private IOrganizationService? _flowsService;
    private bool _signingIn;
    private (string EnvironmentId, MsalPowerAutomateCredential Credential)? _powerAutomateSession;
    private bool _loadingFlows;
    private bool _searchingRuns;
    private bool _loadingAttributes;
    private IReadOnlyList<PowerAutomateFlowRun> _foundRuns = [];
    private Dictionary<string, Dictionary<TriggerOutputAttribute, List<string>>> _attributesByRun = new(StringComparer.Ordinal);
    private (string EnvironmentId, Guid FlowId)? _searchedFlow;

    private readonly BindingList<PowerAutomateFlowRun> _visibleRuns = [];

    public PaFlowSearchControl()
    {
        var now = DateTime.Now;
        _fromDate = CreateDateTimePicker(now.Date.AddDays(-1));
        _toDate = CreateDateTimePicker(now);
        _runsGrid.DataSource = _visibleRuns;
        _runsGrid.CellDoubleClick += OpenRun;
        _filterPanel.FiltersChanged += (_, _) => RefreshVisibleRuns();
        _flowKind.Items.AddRange(["All types", CloudFlowTriggerKind.Automated,
            CloudFlowTriggerKind.Scheduled, CloudFlowTriggerKind.Instant]);
        _flowKind.SelectedIndex = 0;
        _flowKind.SelectedIndexChanged += (_, _) =>
            UpdateFlowPicker((_flowPicker.SelectedItem as DataverseCloudFlow)?.WorkflowId);
        BuildLayout();
        _fromDate.ValueChanged += (_, _) => UpdateSearchAvailability();
        _toDate.ValueChanged += (_, _) => UpdateSearchAvailability();
        _flowPicker.SelectedIndexChanged += (_, _) => UpdateSearchAvailability();
        _signIn.Click += (_, _) => ExecuteMethod(SignInToPowerAutomate);
        _searchRuns.Click += (_, _) => ExecuteMethod(SearchRuns);
        UpdateSearchAvailability();
        Load += (_, _) => ExecuteMethod(LoadFlows);
    }

    public override void UpdateConnection(
        IOrganizationService newService,
        ConnectionDetail detail,
        string actionName,
        object parameter)
    {
        if (!ReferenceEquals(Service, newService))
        {
            _powerAutomateSession = null;
        }
        base.UpdateConnection(newService, detail, actionName, parameter);
        LoadFlows();
        UpdateSearchAvailability();
    }

    private static DateTimePicker CreateDateTimePicker(DateTime value) =>
        new()
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "yyyy-MM-dd HH:mm",
            ShowCheckBox = true,
            Value = value,
            Checked = true,
            Width = 180
        };

    private void BuildLayout()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(8)
        };

        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var toolbar = new ToolStrip
        {
            Dock = DockStyle.Fill,
            GripStyle = ToolStripGripStyle.Hidden,
            AccessibleName = "Flow run actions"
        };
        toolbar.Items.AddRange([_signIn, _searchRuns]);

        var selection = new GroupBox
        {
            Text = "Search criteria",
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8)
        };
        var criteria = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        criteria.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        criteria.Controls.Add(CreateFormRow("Flow type", _flowKind), 0, 0);
        criteria.Controls.Add(CreateFormRow("Cloud flow", _flowPicker), 0, 1);
        criteria.Controls.Add(CreateFormRow(_fromLabel, _fromDate), 0, 2);
        criteria.Controls.Add(CreateFormRow(_toLabel, _toDate), 0, 3);
        selection.Controls.Add(criteria);

        layout.Controls.Add(toolbar, 0, 0);
        layout.Controls.Add(selection, 0, 1);
        var results = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        results.ColumnStyles.Add(_filterColumn);
        results.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        results.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        results.Controls.Add(_filterPanel, 0, 0);
        results.Controls.Add(_runsGrid, 1, 0);
        layout.Controls.Add(results, 0, 2);
        layout.Controls.Add(_progressBar, 0, 3);
        layout.Controls.Add(_status, 0, 4);
        Controls.Add(layout);
    }

    private void UpdateSearchAvailability()
    {
        var datesReversed = _fromDate.Checked && _toDate.Checked && _fromDate.Value > _toDate.Value;
        _fromLabel.BackColor = !_fromDate.Checked || datesReversed ? Color.MistyRose : Color.Transparent;
        _toLabel.BackColor = !_toDate.Checked || datesReversed ? Color.MistyRose : Color.Transparent;
        _toLabel.Text = datesReversed ? "To (must be on or after From)" : "To (local time)";

        var busy = _loadingFlows || _signingIn || _searchingRuns || _loadingAttributes;
        _flowKind.Enabled = !busy;
        _signIn.Enabled = !busy && Service is not null && ConnectionDetail is not null;
        _signIn.Text = _powerAutomateSession is null
            ? "Sign in to Power Automate"
            : "Sign in again";
        _searchRuns.Enabled = !busy &&
            _powerAutomateSession.HasValue &&
            Service is not null &&
            ReferenceEquals(Service, _flowsService) &&
            _flowPicker.SelectedItem is DataverseCloudFlow &&
            _fromDate.Checked && _toDate.Checked && !datesReversed;
    }

    private static TableLayoutPanel CreateFormRow(string label, Control input) =>
        CreateFormRow(new Label { Text = label, AutoSize = true }, input);

    private static TableLayoutPanel CreateFormRow(Label label, Control input)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            AutoSize = true
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        label.Anchor = AnchorStyles.Left;
        row.Controls.Add(label, 0, 0);
        row.Controls.Add(input, 1, 0);
        return row;
    }

    private void LoadFlows()
    {
        var organizationService = Service;
        if (organizationService is null || _loadingFlows || _signingIn || _searchingRuns || _loadingAttributes ||
            ReferenceEquals(_flowsService, organizationService))
        {
            return;
        }

        _flowsService = organizationService;
        _loadingFlows = true;
        _flows = [];
        _flowPicker.Items.Clear();
        UpdateSearchAvailability();
        ClearResults();
        _status.Text = "Loading cloud flows...";

        WorkAsync(new WorkAsyncInfo
        {
            Message = "Load cloud flows...",
            Work = (_, args) =>
            {
                using var dataverse =
                    new DataverseWorkflowClient(organizationService);
                args.Result = dataverse.GetCloudFlowsAsync()
                    .GetAwaiter()
                    .GetResult()
                    .Select(flow => (flow, CloudFlowClassifier.GetTriggerKind(flow.ClientData)))
                    .ToList();
            },
            PostWorkCallBack = args =>
            {
                _loadingFlows = false;
                if (!ReferenceEquals(Service, organizationService))
                {
                    LoadFlows();
                    UpdateSearchAvailability();
                    return;
                }

                if (args.Error is not null)
                {
                    _flowsService = null;
                    _status.Text = "Could not load cloud flows.";
                    UpdateSearchAvailability();
                    ShowErrorDialog(args.Error, "Load cloud flows");
                    return;
                }

                _flows = (List<(DataverseCloudFlow, CloudFlowTriggerKind)>)args.Result;
                UpdateFlowPicker(null);
                _status.Text = $"{_flowPicker.Items.Count} of {_flows.Count} cloud flows shown.";
            }
        });
    }

    private void UpdateFlowPicker(Guid? selectedFlowId)
    {
        var visible = _flows.Where(item => _flowKind.SelectedItem is not CloudFlowTriggerKind kind ||
            item.Kind == kind).Select(item => item.Flow).ToList();
        _flowPicker.BeginUpdate();
        try
        {
            _flowPicker.Items.Clear();
            _flowPicker.Items.AddRange(visible.ToArray());
            _flowPicker.SelectedIndex = visible.FindIndex(flow => flow.WorkflowId == selectedFlowId);
        }
        finally
        {
            _flowPicker.EndUpdate();
        }

        UpdateSearchAvailability();
    }

    private void SignInToPowerAutomate()
    {
        if (!_signIn.Enabled || Service is not { } organizationService ||
            ConnectionDetail is not { } connection)
        {
            return;
        }

        var configuredClientId = Environment.GetEnvironmentVariable("PAFLOWSEARCH_CLIENT_ID");
        var clientId = MsalPowerAutomateCredential.AzurePowerShellClientId;
        if (!string.IsNullOrWhiteSpace(configuredClientId) &&
            (!Guid.TryParse(configuredClientId, out clientId) || clientId == Guid.Empty))
        {
            _status.Text = "PAFLOWSEARCH_CLIENT_ID must be a valid Entra application client ID.";
            return;
        }

        var connectionEnvironmentId = connection.EnvironmentId;
        var connectionTenantId = connection.TenantId;
        _signingIn = true;
        UpdateSearchAvailability();
        _status.Text = "Complete Microsoft sign-in in your browser.";

        WorkAsync(new WorkAsyncInfo
        {
            Message = "Signing in to Power Automate...",
            Work = (_, args) =>
            {
                var environmentId = ParseEnvironmentId(connectionEnvironmentId);
                var tenantId = connectionTenantId;
                if (environmentId is null || tenantId == Guid.Empty)
                {
                    using var dataverse = new DataverseWorkflowClient(organizationService);
                    var organization = dataverse.GetCurrentOrganizationIds();
                    environmentId ??= ParseEnvironmentId(organization.EnvironmentId);
                    if (tenantId == Guid.Empty)
                    {
                        Guid.TryParse(organization.TenantId, out tenantId);
                    }
                }

                if (environmentId is null)
                {
                    throw new InvalidOperationException(
                        "Dataverse did not return a Power Platform environment ID for this connection.");
                }

                using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                var credential = MsalPowerAutomateCredential.SignInAsync(
                        clientId, tenantId == Guid.Empty ? "organizations" : tenantId.ToString(), timeout.Token)
                    .GetAwaiter()
                    .GetResult();
                args.Result = (environmentId, credential);
            },
            PostWorkCallBack = args =>
            {
                _signingIn = false;
                if (!ReferenceEquals(Service, organizationService))
                {
                    LoadFlows();
                    UpdateSearchAvailability();
                    return;
                }

                if (args.Error is not null)
                {
                    UpdateSearchAvailability();
                    _status.Text = "Power Automate sign-in did not complete.";
                    ShowErrorDialog(args.Error, "Sign in to Power Automate");
                    return;
                }

                _powerAutomateSession = ((string, MsalPowerAutomateCredential))args.Result;
                UpdateSearchAvailability();
                _status.Text = "Signed in to Power Automate.";
            }
        });
    }

    private void SearchRuns()
    {
        if (_loadingFlows || _searchingRuns || _loadingAttributes)
        {
            return;
        }

        if (_flowPicker.SelectedItem is not DataverseCloudFlow flow)
        {
            _status.Text = "Select a cloud flow first.";
            return;
        }

        if (_powerAutomateSession is not { } session)
        {
            _status.Text = "Sign in to Power Automate first.";
            return;
        }

        if (!_fromDate.Checked || !_toDate.Checked)
        {
            _status.Text = "Both From and To are required.";
            return;
        }

        var from = new DateTimeOffset(_fromDate.Value);
        var to = new DateTimeOffset(_toDate.Value);
        if (from > to)
        {
            _status.Text = "From must be on or before To.";
            return;
        }

        var organizationService = Service;

        ClearResults();
        _searchingRuns = true;
        _progressBar.Visible = true;
        UpdateSearchAvailability();
        _status.Text = "Searching flow runs...";

        WorkAsync(new WorkAsyncInfo
        {
            Message = "Search flow runs...",
            Work = (_, args) =>
            {
                using var httpClient = new HttpClient();
                var powerAutomate = new PowerAutomateClient(
                    new Uri("https://api.flow.microsoft.com/"), session.Credential, httpClient);
                args.Result = powerAutomate.GetFlowRunsAsync(
                        session.EnvironmentId, flow.WorkflowId, from: from, to: to)
                    .GetAwaiter()
                    .GetResult();
            },
            PostWorkCallBack = args =>
            {
                _progressBar.Visible = false;
                _searchingRuns = false;
                if (!ReferenceEquals(Service, organizationService))
                {
                    LoadFlows();
                    UpdateSearchAvailability();
                    return;
                }

                UpdateSearchAvailability();
                if (args.Error is MsalUiRequiredException)
                {
                    _powerAutomateSession = null;
                    UpdateSearchAvailability();
                    _status.Text = "Sign in to Power Automate again to continue.";
                    return;
                }

                if (args.Error is not null)
                {
                    _status.Text = "Could not load flow runs.";
                    ShowErrorDialog(args.Error, "Search flow runs");
                    return;
                }

                var runs = (IReadOnlyList<PowerAutomateFlowRun>)args.Result;
                _searchedFlow = (session.EnvironmentId, flow.WorkflowId);
                _foundRuns = runs;
                RefreshVisibleRuns();
                LoadTriggerAttributes();
            }
        });
    }

    private void LoadTriggerAttributes()
    {
        if (_loadingAttributes || _loadingFlows || _searchingRuns || _foundRuns.Count == 0)
        {
            return;
        }

        var runs = _foundRuns;
        var service = Service;
        _loadingAttributes = true;
        _status.Text = $"Showing {_foundRuns.Count} runs. Loading trigger fields...";
        UpdateSearchAvailability();

        WorkAsync(new WorkAsyncInfo
        {
            Message = "Loading trigger outputs...",
            Work = (_, args) =>
            {
                using var httpClient = new HttpClient();
                args.Result = FetchTriggerAttributesAsync(runs, httpClient)
                    .GetAwaiter().GetResult();
            },
            PostWorkCallBack = args =>
            {
                _loadingAttributes = false;
                if (!ReferenceEquals(Service, service))
                {
                    LoadFlows();
                    UpdateSearchAvailability();
                    return;
                }

                UpdateSearchAvailability();
                if (args.Error is not null)
                {
                    _status.Text = $"Showing {_foundRuns.Count} runs. Could not load trigger fields.";
                    return;
                }

                var (attributesByRun, unavailable) = ((Dictionary<string, Dictionary<TriggerOutputAttribute, List<string>>>, int))args.Result;
                _attributesByRun = attributesByRun;
                var attributes = attributesByRun.Values.SelectMany(fields => fields.Keys)
                    .Distinct()
                    .OrderBy(field => field.Label, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(field => field.Path, StringComparer.Ordinal)
                    .ToList();
                _filterPanel.SetAttributes(attributes, unavailable);
                _filterPanel.Visible = attributes.Count > 0;
                _filterColumn.Width = attributes.Count > 0 ? FilterPanelWidth : 0;
                RefreshVisibleRuns();
                if (attributes.Count == 0)
                {
                    _status.Text += unavailable > 0
                        ? $" Trigger output unavailable for {unavailable} runs."
                        : " No filterable trigger fields found.";
                }
            }
        });
    }

    private static async Task<(Dictionary<string, Dictionary<TriggerOutputAttribute, List<string>>>, int)>
        FetchTriggerAttributesAsync(IReadOnlyList<PowerAutomateFlowRun> runs, HttpClient httpClient)
    {
        const int maxConcurrentRequests = 6;
        var attributesByRun = new Dictionary<string, Dictionary<TriggerOutputAttribute, List<string>>>(StringComparer.Ordinal);
        var unavailable = 0;
        for (var index = 0; index < runs.Count; index += maxConcurrentRequests)
        {
            var batch = runs.Skip(index).Take(maxConcurrentRequests).Select(async run =>
            {
                try
                {
                    var output = await PowerAutomateClient.GetTriggerOutputAsync(run, httpClient);
                    if (output?.Body.ValueKind is not (null or JsonValueKind.Undefined or JsonValueKind.Null))
                    {
                        return (run.RunId, TriggerOutputFilterPanel.ReadAttributes(output.Body));
                    }
                    if (output?.Headers.ValueKind == JsonValueKind.Object)
                    {
                        return (run.RunId, TriggerOutputFilterPanel.ReadAttributes(output.Headers, "Headers"));
                    }
                }
                catch (Exception exception) when (exception is HttpRequestException or JsonException or OperationCanceledException)
                {
                    // Show unavailable output separately from runs that do not match a filter.
                }
                return (run.RunId, (Dictionary<TriggerOutputAttribute, List<string>>?)null);
            });
            foreach (var (runId, attributes) in await Task.WhenAll(batch))
            {
                if (attributes is null)
                {
                    unavailable++;
                }
                else
                {
                    attributesByRun[runId] = attributes;
                }
            }
        }

        return (attributesByRun, unavailable);
    }

    private void ClearResults()
    {
        _searchedFlow = null;
        _foundRuns = [];
        _attributesByRun.Clear();
        _filterPanel.Reset();
        _filterPanel.Visible = false;
        _filterColumn.Width = 0;
        _runsGrid.Visible = false;
        _visibleRuns.Clear();
    }

    private void RefreshVisibleRuns()
    {
        _visibleRuns.RaiseListChangedEvents = false;
        try
        {
            _visibleRuns.Clear();
            foreach (var run in _foundRuns)
            {
                if (!_filterPanel.HasFilters ||
                    (_attributesByRun.TryGetValue(run.RunId, out var attributes) && _filterPanel.Matches(attributes)))
                {
                    _visibleRuns.Add(run);
                }
            }
        }
        finally
        {
            _visibleRuns.RaiseListChangedEvents = true;
            _visibleRuns.ResetBindings();
        }

        _runsGrid.Visible = _visibleRuns.Count > 0;
        _status.Text = $"Showing {_visibleRuns.Count} of {_foundRuns.Count} runs.";
    }

    private static string? ParseEnvironmentId(string? value)
    {
        const string defaultPrefix = "Default-";
        var id = value?.Trim();
        if (id is null || id.Length == 0)
        {
            return null;
        }

        var isDefault = id.StartsWith(defaultPrefix, StringComparison.OrdinalIgnoreCase);
        var guidText = isDefault ? id.Substring(defaultPrefix.Length) : id;
        if (!Guid.TryParse(guidText, out var guid) || guid == Guid.Empty)
        {
            return null;
        }

        return isDefault ? defaultPrefix + guid : guid.ToString();
    }

    private void OpenRun(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 ||
            _searchedFlow is not { } search ||
            _runsGrid.Rows[e.RowIndex].DataBoundItem is not PowerAutomateFlowRun run)
        {
            return;
        }

        var runUrl =
            $"https://make.powerautomate.com/environments/{search.EnvironmentId}/" +
            $"flows/{search.FlowId}/runs/{run.RunId}";

        Process.Start(new ProcessStartInfo(runUrl)
        {
            UseShellExecute = true
        });
    }
}
