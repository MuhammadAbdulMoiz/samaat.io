using Samaat.App.Features.Details;
using Samaat.App.Features.Info;
using Samaat.App.Shared;
using Samaat.App.Features.Connections;
using Samaat.App.Features.Sound;
using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Samaat.Core.Battery;
using Samaat.Core.Capabilities;
using Samaat.Core.Commands;
using Samaat.Core.Connections;
using Samaat.Core.Devices;
using Samaat.Core.Drivers;
using Samaat.Core.NoiseControl;
using Samaat.Core.Profiles;
using Samaat.Core.Diagnostics;

namespace Samaat.App.Features.Overview;

public sealed partial class DeviceViewModel : ObservableObject, IDisposable
{
    private readonly IEarbudDevice _device;
    private readonly IBatteryFeature? _battery;
    private readonly LowBatteryDetector _alerts;
    private readonly TimeProvider _time;
    private readonly Action<DeviceViewModel, BatteryAlert> _onAlert;
    private readonly Action<string>? _onMessage;
    private readonly IPcLinkFeature? _pcLink;
    private readonly BatteryHistory? _history;
    private DateTimeOffset _trendAt;

    private readonly DeviceProfile? _profile;
    private readonly IReadOnlyList<DeviceProfile> _profiles;
    private readonly Settings.SettingsViewModel? _settings;
    private string? _choice;
    private ResolvedLook? _look;

    public DeviceViewModel(IEarbudDevice device, LowBatteryDetector alerts, TimeProvider time, Action<DeviceViewModel, BatteryAlert> onAlert,
        DeviceProfile? profile = null, IReadOnlyList<DeviceProfile>? profiles = null, Settings.SettingsViewModel? settings = null,
        Action<string>? onMessage = null, BatteryHistory? history = null)
    {
        _device = device;
        _history = history;
        _profile = profile;
        _profiles = profiles ?? [];
        _settings = settings;
        _choice = settings?.GetArtworkChoice(device.Identity.Id);
        _battery = device.GetFeature<IBatteryFeature>();
        _alerts = alerts;
        _time = time;
        _onAlert = onAlert;
        _onMessage = onMessage;
        _pcLink = device.GetFeature<IPcLinkFeature>();
        Initials = string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
        if (Initials.Length == 0)
        {
            Initials = "?";
        }

        Tiles = new ObservableCollection<BatteryTileViewModel>(
            new[] { BatteryComponent.Combined, BatteryComponent.Left, BatteryComponent.Right, BatteryComponent.Case }
                .Select(c => new BatteryTileViewModel(c)));

        NoiseControl = new NoiseControlViewModel(device, time: time);
        Equalizer = new EqualizerViewModel(device, time: time);
        Connections = new ConnectionsViewModel(device, time: time);
        Info = new DeviceInfoViewModel(device, time: time, profile: profile);
        Details = new BluetoothDetailsViewModel(this, profile);

        _device.ConnectionChanged += OnDeviceChanged;
        if (_battery is not null)
        {
            _battery.Changed += OnBatteryChanged;
        }

        Update();
        _seenBefore = true;
    }

    public IEarbudDevice Device => _device;

    public string Name => _device.Identity.Name;

    public string Subtitle => string.Join(" · ", new[]
    {
        // "Audionic · Audionic ParadoX-E" reads twice, so the maker is dropped when the model already names it.
        ContainsWords(_device.Identity.Model, _device.Identity.Manufacturer) ? null : _device.Identity.Manufacturer,
        // The profile names the model when Windows didn't report maker or model.
        _device.Identity.Manufacturer is null && _device.Identity.Model is null ? _profile?.DisplayName : _device.Identity.Model,
        _device.Identity.FirmwareVersion is { } fw ? $"Firmware\u00A0{fw}" : null,
    }.Where(s => !string.IsNullOrWhiteSpace(s) && !ContainsWords(Name, s))); // don't repeat the title

    // Whole words only: "HP" must not match inside "SHP-9500".
    private static bool ContainsWords(string? text, string? phrase) =>
        text is not null && !string.IsNullOrWhiteSpace(phrase)
        && System.Text.RegularExpressions.Regex.IsMatch(text, $@"(?<![\w]){System.Text.RegularExpressions.Regex.Escape(phrase)}(?![\w])",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // A catalogued model's own driver needs the buds connected; until then "Basic" would undersell it.
    private bool WaitsForDriver => DriverRetry.WaitsForConnection(_device);

    // Connected, but the driver didn't open: what is missing can still come, so no claim that the model lacks it.
    private string? MissingPartsText => WaitsForDriver ? "Connect the earbuds to read each bud and the case"
        : DriverRetry.IsRetrying(_device) ? "No levels for left, right and case yet. Samaat tries again by itself"
        : DriverRetry.GaveUp(_device) ? "Couldn't read left, right and case. Press F5 to try again"
        : null;

    private string? MissingLevelText => DriverRetry.IsRetrying(_device) ? "No battery level yet. Samaat tries again by itself"
        : DriverRetry.GaveUp(_device) ? "Couldn't read the battery. Press F5 to try again"
        : null;

    public string TierText => WaitsForDriver ? "Connect for full support" : DriverRetry.IsRetrying(_device) ? "Trying again for full support" : CapabilityText.Tier(_device.Identity.Tier);

    public string TierDescription => WaitsForDriver ? "Samaat speaks this model's own protocol once the earbuds are connected"
        : DriverRetry.IsRetrying(_device) ? "The earbuds haven't answered in this model's own protocol yet"
        : DriverRetry.GaveUp(_device) ? "The earbuds didn't answer in this model's own protocol. Press F5 to try again"
        : _device.Identity.Tier switch
    {
        SupportTier.Full => "Samaat speaks this model's own protocol",
        SupportTier.Standard => "Standard Bluetooth services only",
        _ => "What your operating system reports",
    };

    /// <summary>All four battery components, reported or not.</summary>
    public ObservableCollection<BatteryTileViewModel> Tiles { get; }

    /// <summary>The components shown as gauges in the hero, in display order.</summary>
    public ObservableCollection<BatteryTileViewModel> HeroTiles { get; } = [];

    /// <summary>Components this device doesn't report, shown as small chips rather than empty gauges.</summary>
    public ObservableCollection<BatteryTileViewModel> NotReported { get; } = [];

    public NoiseControlViewModel NoiseControl { get; }

    public EqualizerViewModel Equalizer { get; }

    /// <summary>Shared by all devices; owned and disposed by the main view model.</summary>
    public Sound.AudioShareViewModel? Share { get; set; }

    /// <summary>The Links page's "Your phone" card; set by the shell.</summary>
    public Phone.PhoneMoveViewModel? PhoneMove { get; set; }

    /// <summary>The phone handoff is switched off (<see cref="AppOptions.PhoneHandoff"/>): the Links page says it's coming.</summary>
    public bool ShowPhoneComingSoon { get; set; }

    public ConnectionsViewModel Connections { get; }

    public DeviceInfoViewModel Info { get; }

    /// <summary>Bluetooth IDs, address and services; separate from <see cref="Info"/>, the diagnostics page.</summary>
    public BluetoothDetailsViewModel Details { get; }

    /// <summary>Two letters for the collapsed sidebar rail.</summary>
    public string Initials { get; }

    /// <summary>The photo of the model in the current look; null when the look is one of the "?" drawings.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasArtworkImage), nameof(ShowDrawnBuds), nameof(ShowDrawnHeadset))]
    public partial Avalonia.Media.Imaging.Bitmap? ArtworkImage { get; set; }

    public bool HasArtworkImage => ArtworkImage is not null;

    /// <summary>How the model on show is made, when one picture shows all of it; null when it's in pieces or a drawing or photo.</summary>
    [ObservableProperty]
    public partial UI.Solids.SolidPiece? WholeSolid { get; set; }

    public bool ShowDrawnBuds => !HasArtworkImage && HasBuds;

    public bool ShowDrawnHeadset => !HasArtworkImage && !HasBuds;

    /// <summary>The light this device stands in on the stage, from its own picture.</summary>
    [ObservableProperty]
    public partial Avalonia.Media.Color Tone { get; set; } = UI.Controls.StageTone.Neutral;

    /// <summary>The same picture for the small places: shrinking the big one that far while drawing would leave jagged edges.</summary>
    [ObservableProperty]
    public partial Avalonia.Media.Imaging.Bitmap? ArtworkThumb { get; set; }

    private const int ThumbPixels = 132; // 44 px at up to 300% display scaling

    private static Avalonia.Media.Imaging.Bitmap? LoadArtwork(string? path) => LoadArtwork(path, null);

    private static Avalonia.Media.Imaging.Bitmap? LoadArtwork(string? path, int? width)
    {
        try
        {
            if (path is null || width is null)
            {
                return path is null ? null : new Avalonia.Media.Imaging.Bitmap(path);
            }

            using var file = File.OpenRead(path);
            return Avalonia.Media.Imaging.Bitmap.DecodeToWidth(file, width.Value, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
        }
        catch (Exception e)
        {
            SamaatLog.Warn("Artwork", $"Couldn't load {path}; drawing the artwork instead", e);
            return null; // a broken image file falls back to the drawn artwork
        }
    }

    /// <summary>Left bud, right bud and case photos with their figures; empty unless the look is the split photo.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ArtworkPartViewModel> ArtworkParts { get; set; } = [];

    /// <summary>The rail shows the split photo: all three parts exist and the device reports each bud.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArtworkShowsLevels))]
    public partial bool ShowArtworkParts { get; set; }

    /// <summary>One picture with a "?": no photo, and the device reports a combined level.</summary>
    [ObservableProperty]
    public partial bool ShowUnknownSingle { get; set; }

    /// <summary>The drawn left bud, right bud and case, with one "?" badge, each with its own figure.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArtworkShowsLevels))]
    public partial bool ShowUnknownPieces { get; set; }

    /// <summary>The artwork gives each piece its own level, so the rail doesn't repeat one of them in large type.</summary>
    public bool ArtworkShowsLevels => ShowArtworkParts || ShowUnknownPieces;

    /// <summary>The "Change look" menu (<see cref="ArtworkLook.Menu"/>).</summary>
    public ObservableCollection<LookOptionViewModel> LookOptions { get; } = [];

    /// <summary>
    /// Set by the view. A clicked entry has to stay in the menu until the menu has closed around it, so a new look's entries
    /// wait for that.
    /// </summary>
    public bool IsLookMenuOpen
    {
        get;
        set
        {
            field = value;
            ShowLooks();
        }
    }

    private void ShowLooks()
    {
        if (IsLookMenuOpen || _menu == _shownMenu)
        {
            return;
        }

        _shownMenu = _menu;
        LookOptions.Clear(); // the same list, filled anew: a menu that has been open doesn't take another one
        foreach (var entry in ArtworkLook.Menu(_choice, _profile, _profiles, OwnPicture is not null))
        {
            LookOptions.Add(new LookOptionViewModel(entry, ChangeLook));
        }
    }

    /// <summary>Asks for a picture file; set by the window, which owns the dialog. Null (also as an answer) is no picture.</summary>
    public Func<Task<Stream?>>? PickPicture { get; set; }

    private string? OwnPicture => _settings?.OwnPictures.Find(_device.Identity.Id);

    /// <summary>Picks an artwork look for this device, a key of the "Change look" menu, and remembers it.</summary>
    [RelayCommand]
    private void ChangeLook(string? key)
    {
        switch (key)
        {
            case ArtworkLook.ChooseOwn:
                _ = ChooseOwnPictureAsync();
                return;
            case ArtworkLook.RemoveOwn:
                RemoveOwnPicture();
                return;
        }

        _choice = key is null or ArtworkLook.Automatic ? null : key;
        _settings?.SetArtworkChoice(_device.Identity.Id, _choice);
        ApplyLook();
    }

    /// <summary>Takes in a picture the person picks: a small copy is kept on this computer, the file itself isn't touched.</summary>
    public async Task ChooseOwnPictureAsync()
    {
        if (_settings is null || PickPicture is null)
        {
            return;
        }

        try
        {
            await using var file = await PickPicture();
            if (file is null)
            {
                return;
            }

            var (picture, problem) = await Task.Run(() => (UI.OwnPicture.Read(file, out var p), p));
            if (picture is null)
            {
                _onMessage?.Invoke(problem!);
                return;
            }

            _settings.OwnPictures.Save(_device.Identity.Id, picture);
        }
        catch (Exception e) // Windows' file dialog fails in its own ways
        {
            SamaatLog.Warn("Artwork", "Couldn't take in the chosen picture", e);
            _onMessage?.Invoke("Samaat couldn't open or keep that picture. Try another file.");
            return;
        }

        _look = null; // the file has the same name as the one before it
        ChangeLook(ArtworkLook.Own);
    }

    private void RemoveOwnPicture()
    {
        try
        {
            _settings?.OwnPictures.Remove(_device.Identity.Id);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            SamaatLog.Warn("Artwork", "Couldn't remove the picture", e);
            _onMessage?.Invoke("Samaat couldn't remove that picture. Try again.");
            return;
        }

        ChangeLook(_choice == ArtworkLook.Own ? ArtworkLook.Automatic : _choice);
    }

    private void ApplyLook() =>
        ApplyLook(Tile(BatteryComponent.Left).IsReported || Tile(BatteryComponent.Right).IsReported);

    /// <summary>
    /// Which artwork to draw. A photo needs the profile's full photo; its part photos are used only with it and when each bud is reported.
    /// A choice that names no usable model (a removed profile, or one without a photo) acts as Automatic.
    /// </summary>
    public static ResolvedLook ResolveLook(string? choice, DeviceProfile? matched, IReadOnlyList<DeviceProfile> profiles, bool reportsBuds, bool looksLikeEarbuds,
        string? ownPicture = null)
    {
        // looksLikeEarbuds only picks the drawn silhouette inside UnknownSingle, which the view does from HasBuds.
        _ = looksLikeEarbuds;
        return ArtworkLook.Resolve(choice, matched, profiles, reportsBuds, ownPicture);
    }

    private void ApplyLook(bool reportsBuds)
    {
        var own = OwnPicture;
        var look = ResolveLook(_choice, _profile, _profiles, reportsBuds, LooksLikeEarbuds, own);
        var menu = (ArtworkLook.MenuKey(_choice, _profiles, own is not null), own is not null);
        if (!Equals(look, _look))
        {
            _look = look;
            var oldImage = ArtworkImage;
            var oldParts = ArtworkParts;
            var oldThumb = ArtworkThumb;
            ArtworkImage = LoadArtwork(look.Image);
            if (look.Image is not null && ArtworkImage is null)
            {
                look = _look = new ResolvedLook(reportsBuds ? LookKind.UnknownPieces : LookKind.UnknownSingle); // no photo to show
            }

            ArtworkThumb = ArtworkImage is null ? null : LoadArtwork(look.Image, ThumbPixels);
            Tone = UI.Controls.StageTone.Of(ArtworkImage);
            ArtworkParts = look.Kind == LookKind.PartsPhoto ? LoadArtworkParts(look.Profile!.PartImages) : [];
            if (look.Kind == LookKind.PartsPhoto && ArtworkParts.Count != 3)
            {
                look = _look = new ResolvedLook(LookKind.Photo, look.Profile); // a broken part photo keeps the whole photo
            }

            // The same look in 3D: only what is on the stage, since it's built on this computer
            UI.Solids.SolidPiece? Solid(string piece) =>
                look.Profile?.Shape is { } shape ? new UI.Solids.SolidPiece(shape, look.Profile.ShapeLook, piece) : null;
            WholeSolid = look.Kind == LookKind.Photo ? Solid(UI.Solids.ShapeRecipe.Whole) : null;
            Figures[1].Solid = look.Kind == LookKind.PartsPhoto ? Solid(UI.Solids.ShapeRecipe.Left) : null;
            Figures[2].Solid = look.Kind == LookKind.PartsPhoto ? Solid(UI.Solids.ShapeRecipe.Right) : null;
            Figures[3].Solid = look.Kind == LookKind.PartsPhoto ? Solid(UI.Solids.ShapeRecipe.Case) : null;
            FillCase();

            ShowArtworkParts = look.Kind == LookKind.PartsPhoto;
            Figures[0].Photo = ArtworkImage;
            foreach (var figure in Figures.Skip(1))
            {
                figure.Photo = ArtworkParts.FirstOrDefault(p => p.Figure == figure)?.Image;
            }

            ShowUnknownSingle = look.Kind == LookKind.UnknownSingle;
            ShowUnknownPieces = look.Kind == LookKind.UnknownPieces;
            oldThumb?.Dispose();
            DisposeArtwork(oldImage, oldParts); // after the bindings moved on to the new values
        }

        _menu = menu;
        ShowLooks();
    }

    private (string Key, bool HasOwn)? _menu, _shownMenu;

    private static void DisposeArtwork(Avalonia.Media.Imaging.Bitmap? image, IReadOnlyList<ArtworkPartViewModel> parts)
    {
        image?.Dispose();
        foreach (var part in parts)
        {
            part.Image.Dispose();
        }
    }

    private IReadOnlyList<ArtworkPartViewModel> LoadArtworkParts(ProfilePartImages? images)
    {
        var bitmaps = images is null ? [] : new[] { images.Left, images.Right, images.Case }.Select(p => LoadArtwork(p)).ToList();
        return bitmaps.Count == 3 && bitmaps.All(b => b is not null)
            ? bitmaps.Zip(Figures.Skip(1), (bitmap, figure) => new ArtworkPartViewModel(figure, bitmap!)).ToList()
            : [];
    }

    public string ArtworkLabel =>$"{Name} {(HasBuds ? "earbuds" : "headset")}";

    private bool LooksLikeEarbuds => DeviceNames.LooksLikeEarbuds($"{Name} {Subtitle}");

    /// <summary>The four numbers of the battery panel: overall, left, right, case.</summary>
    public ObservableCollection<BatteryFigureViewModel> Figures { get; } =
        [new("Lowest bud"), new("Left bud"), new("Right bud"), new("Case")];

    /// <summary>The pieces in the hero, laid out as in the hand: left bud, case, right bud.</summary>
    public IReadOnlyList<BatteryFigureViewModel> HeroPieces => [Figures[1], Figures[3], Figures[2]];

    /// <summary>What a Glance card shows: the pieces, or the one level of a device without them.</summary>
    public IReadOnlyList<BatteryFigureViewModel> GlancePieces => ShowsComponentFigures ? HeroPieces : [Figures[0]];

    /// <summary>The levels under a picture of the whole device: each piece it reports, or none for a headset.</summary>
    public IReadOnlyList<BatteryFigureViewModel> PieceFigures => ShowsComponentFigures ? [Figures[1], Figures[2], Figures[3]] : [];

    /// <summary>The battery over the last day.</summary>
    public BatteryTrendViewModel Trend { get; } = new();

    /// <summary>The figures the battery panel shows: all four for earbuds, only the overall level otherwise.</summary>
    public ObservableCollection<BatteryFigureViewModel> ShownFigures { get; } = [];

    /// <summary>True when left, right or case is reported, so the battery panel shows four tiles instead of one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GlancePieces), nameof(PieceFigures))]
    public partial bool ShowsComponentFigures { get; set; }

    /// <summary>True when this device is the one shown in the workspace (false in Settings).</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    /// <summary>The device reports a left or right bud, so the artwork shows a pair of buds.</summary>
    [ObservableProperty]
    public partial bool HasBuds { get; set; }

    [ObservableProperty]
    public partial bool HasSummary { get; set; }

    [ObservableProperty]
    public partial string SummaryFigure { get; set; } = "–";

    [ObservableProperty]
    public partial string SummaryUnit { get; set; } = "";

    /// <summary>"78%", or "–" when the device reports no level.</summary>
    [ObservableProperty]
    public partial string SummaryShort { get; set; } = "–";

    /// <summary>Where the overall level comes from, e.g. "from Windows".</summary>
    [ObservableProperty]
    public partial string BatterySourceMeta { get; set; } = "";

    [ObservableProperty]
    public partial string BatteryAccessibleText { get; set; } = "Battery not reported";

    [ObservableProperty]
    public partial string RowAccessibleText { get; set; } = "";

    /// <summary>Connection and support tier as one line.</summary>
    [ObservableProperty]
    public partial string StatusLineText { get; set; } = "";

    /// <summary>One short sentence under the battery panel title: why some figures are "–".</summary>
    [ObservableProperty]
    public partial string BatteryReasonText { get; set; } = "";

    /// <summary>Something is missing from the stage, so <see cref="BatteryReasonText"/> is worth reading there.</summary>
    [ObservableProperty]
    public partial bool HasBatteryGap { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowConnect), nameof(ShowDisconnect), nameof(LinkAccessibleName), nameof(LinkStateText), nameof(LinkDetailText),
        nameof(ShowLinkNote), nameof(LinkNoteText), nameof(ConnectText), nameof(DisconnectText), nameof(HasLinkMenu), nameof(LinkChipText), nameof(LinkMenuName))]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand), nameof(DisconnectCommand))]
    public partial bool IsConnected { get; set; }

    /// <summary>True for a moment after the earbuds connect: the pieces come out of their case (Styles/Motion.axaml).</summary>
    [ObservableProperty]
    public partial bool HasJustConnected { get; set; }

    private static readonly TimeSpan JustConnectedFor = TimeSpan.FromSeconds(1.5);
    private readonly bool _seenBefore;
    private ITimer? _justConnected;

    partial void OnIsConnectedChanged(bool oldValue, bool newValue)
    {
        _justConnected?.Dispose();
        _justConnected = null;
        _letGo = !newValue && (_lettingGo || HasLinkError); // a Disconnect that seemed to fail can still arrive late
        LinkError = null;
        HasJustConnected = newValue && _seenBefore; // connected when Samaat started is not news
        if (HasJustConnected)
        {
            _justConnected = _time.CreateTimer(_ => Dispatcher.UIThread.Post(() => HasJustConnected = false), null, JustConnectedFor, Timeout.InfiniteTimeSpan);
        }
    }

    // Connect and disconnect from this computer. This type owns the single in-flight link operation;
    // the hero, the Links page and the tray all go through the two commands.
    private static readonly TimeSpan LinkTimeout = TimeSpan.FromSeconds(20);

    public bool HasPcLink => _pcLink is not null;

    public bool ShowConnect => HasPcLink && !IsConnected;

    public bool ShowDisconnect => HasPcLink && IsConnected;

    public bool ShowSettingsFallback => !HasPcLink;

    public string SettingsFallbackText => "Use Windows Bluetooth settings to connect this device.";

    public string LinkAccessibleName => IsConnected ? $"Disconnect {Name} from this computer" : $"Connect {Name} to this computer";

    /// <summary>The Links page headline for this computer: the state, or the request in flight.</summary>
    public string LinkStateText => IsLinkBusy
        ? IsConnected ? "Disconnecting…" : "Connecting…"
        : IsConnected ? "Connected" : "Not connected";

    /// <summary>One line under the headline: what the state means, or where to change it.</summary>
    public string LinkDetailText =>
        IsLinkBusy ? "Waiting for the earbuds to respond"
        : !HasPcLink ? "Connect or disconnect in Windows Bluetooth settings"
        : IsConnected ? "Battery, sound and controls work from here"
        : _letGo ? "They stay paired. Connect brings them back."
        : "Connect to see battery and change settings";

    private bool _lettingGo; // Disconnect was pressed and is under way
    private bool _letGo; // it was Disconnect that ended this link, not the case or the range

    /// <summary>Why the last Connect or Disconnect didn't work; null once the state changes or the next try starts.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLinkNote), nameof(LinkNoteText), nameof(HasLinkError))]
    public partial string? LinkError { get; private set; }

    public bool HasLinkError => LinkError is not null;

    /// <summary>The line under the name (LinkNote): not connected, or a try that failed.</summary>
    public bool ShowLinkNote => ShowConnect || HasLinkError;

    public string LinkNoteText => LinkError ?? LinkDetailText;

    /// <summary>The state under the name opens a small panel (LinkMenu): Disconnect is in there, or the way to Windows' settings.</summary>
    public bool HasLinkMenu => IsConnected || !HasPcLink;

    /// <summary>The state in one or two words, also while it is changing.</summary>
    public string LinkChipText => IsLinkBusy ? LinkStateText : ConnectionText;

    /// <summary>In the panel, before the button: what pressing it means.</summary>
    public string LinkMenuText => HasPcLink ? "Sound and controls stop here. They stay paired, so you can connect again any time."
        : "Windows doesn't let Samaat connect or disconnect this device. Its own Bluetooth settings can.";

    public string LinkMenuName => $"{LinkChipText}. Open to {(HasPcLink ? "disconnect" : "see where to change it")}";

    public string ConnectText => IsLinkBusy && !IsConnected ? "Connecting…" : "Connect";

    public string DisconnectText => IsLinkBusy && IsConnected ? "Disconnecting…" : "Disconnect";

    /// <summary>Why Connect or Disconnect is unavailable right now; null when it isn't.</summary>
    public string? LinkDisabledReason => IsLinkBusy ? "Wait for the current request to finish" : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LinkStateText), nameof(LinkDetailText), nameof(LinkDisabledReason), nameof(LinkNoteText), nameof(ConnectText), nameof(DisconnectText), nameof(LinkChipText), nameof(LinkMenuName))]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand), nameof(DisconnectCommand))]
    public partial bool IsLinkBusy { get; set; }

    private bool CanConnect() => _pcLink is not null && !IsLinkBusy && !IsConnected;

    private bool CanDisconnect() => _pcLink is not null && !IsLinkBusy && IsConnected;

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private Task ConnectAsync() => CanConnect() ? RunLinkAsync(_pcLink!.ConnectAsync) : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanDisconnect))]
    private Task DisconnectAsync() => CanDisconnect() ? RunLinkAsync(_pcLink!.DisconnectAsync) : Task.CompletedTask;

    private async Task RunLinkAsync(Func<CancellationToken, Task<CommandResult>> command)
    {
        var (verb, wasConnected) = (IsConnected ? "disconnect" : "connect", IsConnected);
        IsLinkBusy = true;
        _lettingGo = wasConnected;
        LinkError = null;
        string? failure = null;
        try
        {
            var result = await CommandRunner.RunAsync(_device.Identity.Id, "Connecting or disconnecting this computer", command, LinkTimeout, _time);
            if (!result.Succeeded)
            {
                failure = $"Couldn't {verb} {Name}. {result.UserMessage}";
            }
        }
        finally
        {
            IsLinkBusy = false;
            Update();
            _lettingGo = false;
            if (failure is not null && IsConnected == wasConnected)
            {
                LinkError = failure;
                _onMessage?.Invoke(failure);
            }
        }
    }

    [RelayCommand]
    private void OpenBluetoothSettings()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _onMessage?.Invoke("Couldn't open Windows Bluetooth settings.");
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LinkChipText), nameof(LinkMenuName))]
    public partial string ConnectionText { get; set; } = "";

    /// <summary>Short battery summary for the device switcher.</summary>
    [ObservableProperty]
    public partial string SummaryText { get; set; } = "";

    /// <summary>Every level as the device last reported it, for the tray.</summary>
    [ObservableProperty]
    public partial BatteryState Levels { get; set; } = BatteryState.Empty;

    [ObservableProperty]
    public partial double SummaryPercent { get; set; }

    [ObservableProperty]
    public partial bool SummaryIsLow { get; set; }

    [ObservableProperty]
    public partial string SourceText { get; set; } = "";

    [ObservableProperty]
    public partial string LastUpdatedText { get; set; } = "–";

    /// <summary>False until some piece has reported a level, so "Updated …" never shows next to "Waiting for a reading".</summary>
    [ObservableProperty]
    public partial bool HasLastUpdate { get; set; }

    /// <summary>The most urgent battery problem on this device right now, if any.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAlert))]
    public partial string? AlertText { get; set; }

    [ObservableProperty]
    public partial bool AlertIsCritical { get; set; }

    public bool HasAlert => AlertText is not null;

    [ObservableProperty]
    public partial bool HasNotReported { get; set; }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (_battery is null)
        {
            return;
        }

        // Watch for a reading during the refresh rather than comparing timestamps: equal levels and clocks still count.
        var answered = false;
        void OnReading(object? sender, BatteryState state) => answered = true;
        _battery.Changed += OnReading;
        try
        {
            await _battery.RefreshAsync();
        }
        finally
        {
            _battery.Changed -= OnReading;
        }

        if (!answered)
        {
            _onMessage?.Invoke($"{Name} sent no new battery reading. Samaat shows its next update as soon as it arrives.");
        }
    }

    public void UpdateAges()
    {
        var now = _time.GetUtcNow();
        foreach (var tile in Tiles)
        {
            tile.UpdateAge(now);
        }

        var updated = HeroTiles.FirstOrDefault(t => t.UpdatedText != "")?.UpdatedText.Replace("Updated ", "");
        LastUpdatedText = updated ?? "–";
        HasLastUpdate = updated is not null;
        if ((now - _trendAt).Duration() >= TrendInterval)
        {
            UpdateTrend(now);
        }
    }

    // A level that stays the same is still a reading, or a slow battery would look like a time nobody was watching.
    private static readonly TimeSpan TrendInterval = TimeSpan.FromSeconds(30);

    private void UpdateTrend(DateTimeOffset now)
    {
        _trendAt = now;
        var id = _device.Identity.Id;
        if (IsConnected && HasSummary)
        {
            _history?.Add(id, (int)SummaryPercent, HeroTiles.Any(t => t.IsCharging && t.Component != BatteryComponent.Case));
        }

        Trend.Update(_history?.For(id) ?? [], now, _time.LocalTimeZone, IsConnected, HasSummary, _alerts.Policy.LowThreshold);
    }

    private BatteryTileViewModel Tile(BatteryComponent component) => Tiles.Single(t => t.Component == component);

    private void OnDeviceChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(Update);

    private void OnBatteryChanged(object? sender, BatteryState state) => Dispatcher.UIThread.Post(Update);

    private void UpdateFigures(int? summary, bool buds)
    {
        var overall = Figures[0];
        overall.IsReported = HasSummary;
        overall.HasLevel = HasSummary;
        overall.Value = SummaryFigure;
        overall.Unit = SummaryUnit;
        overall.Percent = summary ?? 0;
        overall.IsLow = summary <= _alerts.Policy.LowThreshold && summary > _alerts.Policy.CriticalThreshold;
        overall.IsCritical = summary <= _alerts.Policy.CriticalThreshold;
        overall.Meta = HasSummary ? BatterySourceMeta : IsConnected ? "Not reported" : "Waiting for a reading";

        foreach (var (figure, component) in Figures.Skip(1).Zip([BatteryComponent.Left, BatteryComponent.Right, BatteryComponent.Case]))
        {
            var tile = Tile(component);
            figure.IsReported = tile.IsReported;
            figure.HasLevel = tile.HasLevel;
            figure.Value = tile.HasLevel ? ((int)tile.Percent).ToString() : "–";
            figure.Unit = tile.HasLevel ? "%" : "";
            figure.Percent = tile.Percent;
            figure.IsLow = tile.IsLow;
            figure.IsCritical = tile.IsCritical;
            figure.IsCharging = tile.IsCharging;
            figure.Reading = !tile.IsReported ? $"{figure.Label}, not reported"
                : !tile.HasLevel ? $"{figure.Label}, no reading"
                : $"{figure.Label}, {(int)tile.Percent} percent{(tile.IsCharging ? ", charging" : tile.StateText == "Full" ? ", fully charged" : "")}";
            if (figure.IsBud)
            {
                Place(figure, Levels.Get(component));
            }

            // Nobody listens through a case, so "In use" is for the buds only.
            figure.Meta = !tile.IsReported ? "Not reported"
                : component == BatteryComponent.Case && tile.DetailText == "In use" ? (tile.IsLow || tile.IsCritical ? tile.StateText : "")
                : string.Join(" · ", new[] { tile.IsLow || tile.IsCritical ? tile.StateText : "", tile.DetailText }.Where(t => t.Length > 0));
        }

        // Collapse to Lowest bud only when no component (left, right or case) is reported.
        var components = Figures.Skip(1).Any(f => f.IsReported);
        var shown = components ? Figures.ToList() : [overall];
        ShowsComponentFigures = components;
        // A headset, or buds that share one level, have no "lowest bud"; the phone app words it the same way.
        Figures[0].Label = components ? "Lowest bud" : "Battery";
        if (!ShownFigures.SequenceEqual(shown))
        {
            ShownFigures.Clear();
            foreach (var figure in shown)
            {
                ShownFigures.Add(figure);
            }
        }

        var missing = Figures.Skip(1).Where(f => !f.IsReported).Select(f => f.Label.ToLowerInvariant()).ToList();
        var noLevel = Figures.Skip(1).Where(f => f.IsReported && !f.HasLevel).Select(f => f.Label.ToLowerInvariant()).ToList();
        var notReported = missing.Count > 0 ? $"the {string.Join(" and ", missing)} {(missing.Count == 1 ? "isn't" : "aren't")} reported by this device" : null;
        var waiting = noLevel.Count > 0 ? $"No level from the {string.Join(" and ", noLevel)} yet" : null;
        HasBatteryGap = components ? waiting is not null || notReported is not null
            : HasBuds || !HasSummary; // one level is all a headset has to say
        BatteryReasonText = !HasSummary && !components
            ? IsConnected ? MissingLevelText ?? "This device reports no battery level" : "Connect the device to read its battery"
            : !components ? MissingPartsText ?? "Left, right and case aren't reported for this device"
            : (waiting, notReported) switch
            {
                ({ } w, { } n) => $"{w}, and {n}",
                ({ } w, null) => w,
                (null, { } n) => char.ToUpperInvariant(n[0]) + n[1..],
                _ => "Each level is reported by the earbuds",
            };
    }

    private UI.Solids.BudPlacement? _leftBud, _rightBud;

    /// <summary>
    /// Puts a bud on its ring or in the case, by what the earbuds themselves say. Earbuds that aren't connected are both in
    /// it. A connected pair with neither bud connected is a reading that makes no sense: then nothing changes.
    /// </summary>
    private void Place(BatteryFigureViewModel figure, BatteryReading? reading)
    {
        static bool Gone(BatteryReading? r) => r?.Status == BudStatus.Disconnected;
        var nonsense = IsConnected && Gone(Levels.Get(BatteryComponent.Left)) && Gone(Levels.Get(BatteryComponent.Right));
        ref var bud = ref figure.IsRightBud ? ref _rightBud : ref _leftBud;
        bud ??= new UI.Solids.BudPlacement(figure, _time, FillCase);
        var away = BatteryState.IsPutAway(reading);
        if (!nonsense)
        {
            bud.Report(away || !IsConnected);
        }

        figure.Place = !IsConnected || !away || nonsense ? "" : Gone(reading) ? "not connected" : "in the case";
    }

    /// <summary>The case on the stage holds the buds that aren't on their rings.</summary>
    private void FillCase()
    {
        if (Figures[3].Solid is { } box)
        {
            Figures[3].Solid = box with
            {
                Holds = (_leftBud?.IsInCase == true ? UI.Solids.HeldBuds.Left : 0) | (_rightBud?.IsInCase == true ? UI.Solids.HeldBuds.Right : 0),
            };
        }
    }

    private void Update()
    {
        var now = _time.GetUtcNow();
        var state = _battery?.Current ?? BatteryState.Empty;
        var capabilities = new CapabilitySet(BatteryCapabilities.For(_device));

        IsConnected = _device.Connection == ConnectionState.Connected;
        ConnectionText = _device.Connection switch
        {
            ConnectionState.Connected => "Connected",
            ConnectionState.Connecting => "Connecting…",
            _ => "Disconnected",
        };

        foreach (var tile in Tiles)
        {
            var capability = capabilities.Get(BatteryCapabilities.FeatureFor(tile.Component));
            tile.Update(capability, state.Get(tile.Component), _alerts.Policy, now);
        }

        // Buds layout when either bud is reported; otherwise a single gauge for the combined level.
        var buds = Tile(BatteryComponent.Left).IsReported || Tile(BatteryComponent.Right).IsReported;
        var hero = buds
            ? Tiles.Where(t => t.Component != BatteryComponent.Combined && t.IsReported).OrderBy(t => t.Component).ToList()
            : Tiles.Where(t => t.Component == BatteryComponent.Combined).ToList();
        Tile(BatteryComponent.Combined).IsVisible = !buds;
        Sync(HeroTiles, hero);
        Sync(NotReported, Tiles.Where(t => !t.IsReported && !hero.Contains(t) && !(buds && t.IsCombined)).ToList());
        HasNotReported = NotReported.Count > 0;

        Levels = state;
        var summary = state.SummaryPercent;
        SummaryText = summary is { } s ? $"{s}%" : IsConnected ? "?" : "–";
        SummaryPercent = summary ?? 0;
        SummaryIsLow = summary <= _alerts.Policy.LowThreshold;

        var urgent = HeroTiles.Where(t => t.IsCritical || t.IsLow).OrderBy(t => t.Percent).FirstOrDefault();
        AlertText = urgent is null ? null : $"{urgent.Label} {(urgent.IsCritical ? "critically low" : "low")} · {urgent.PercentText}";
        AlertIsCritical = urgent?.IsCritical == true;

        SourceText = _battery?.Source switch
        {
            CapabilitySource.OperatingSystem => "Windows (single level)",
            CapabilitySource.StandardService => "Bluetooth Battery Service",
            CapabilitySource.Simulator => "Simulator",
            CapabilitySource.Profile or CapabilitySource.RuntimeQuery => "Device protocol",
            _ => "Not reported",
        };

        HasBuds = buds || LooksLikeEarbuds;
        ApplyLook(buds);
        HasSummary = summary is not null;
        SummaryFigure = summary is { } figure ? figure.ToString() : "–";
        SummaryUnit = HasSummary ? "%" : "";
        SummaryShort = HasSummary ? $"{summary}%" : "–";
        BatterySourceMeta = !HasSummary ? (IsConnected ? "not reported" : "waiting for a reading") : _battery?.Source switch
        {
            CapabilitySource.OperatingSystem => "from Windows",
            CapabilitySource.StandardService => "from Bluetooth Battery Service",
            CapabilitySource.Simulator => "from simulator",
            CapabilitySource.Profile or CapabilitySource.RuntimeQuery => "from device protocol",
            _ => "not reported",
        };
        BatteryAccessibleText = HasSummary ? $"Battery {summary} percent" : "Battery not reported";
        RowAccessibleText = $"{Name}, {(HasSummary ? $"{summary}%" : "battery not reported")}, {ConnectionText}";
        StatusLineText = $"{ConnectionText} · {TierText}";
        OnPropertyChanged(nameof(TierText));
        OnPropertyChanged(nameof(TierDescription));
        UpdateFigures(summary, buds);
        UpdateTrend(now);

        UpdateAges();

        // Windows keeps the last level of disconnected earbuds; a stale one must not alert. The detector keeps
        // its state while skipped, so a still-low level alerts once the device connects.
        if (!IsConnected)
        {
            return;
        }

        foreach (var alert in _alerts.Evaluate(_device.Identity.Id, state))
        {
            _onAlert(this, alert);
        }
    }

    /// <summary>Updates a collection in place only when its membership changed, so bound views don't flicker.</summary>
    private static void Sync(ObservableCollection<BatteryTileViewModel> target, IReadOnlyList<BatteryTileViewModel> items)
    {
        if (target.SequenceEqual(items))
        {
            return;
        }

        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }

    public void Dispose()
    {
        _device.ConnectionChanged -= OnDeviceChanged;
        _justConnected?.Dispose();
        _leftBud?.Dispose();
        _rightBud?.Dispose();
        ArtworkThumb?.Dispose();
        DisposeArtwork(ArtworkImage, ArtworkParts);
        if (_battery is not null)
        {
            _battery.Changed -= OnBatteryChanged;
        }

        _alerts.Forget(_device.Identity.Id);
        NoiseControl.Dispose();
        Equalizer.Dispose();
        Connections.Dispose();
        Info.Dispose();
        Details.Dispose();
        PhoneMove?.Dispose();
    }
}
