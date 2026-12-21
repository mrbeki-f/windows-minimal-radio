using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.Web.WebView2.Core;
using Windows.Devices.Geolocation;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Windows.Media.Core;
using Windows.Media.Playback;
using WinPlayer = Windows.Media.Playback.MediaPlayer;
using IOPath = System.IO.Path;
using ShapePath = System.Windows.Shapes.Path;

namespace MinimalRadio
{
    class Station
    {
        public double Freq; public string Name; public string Genre; public string Url; public bool Web;
        public string Official;   // broadcaster's own web player, played hidden inside the app
        public string Feed;       // podcasts: the show's public RSS feed; Url is filled with its latest episode when played
        public string Episode;    // podcasts: latest episode title
        public bool Podcast { get { return Feed != null; } }
        public string Key { get { return Feed ?? Url; } }
        public Station(double f, string n, string g, string u, bool web) { Freq = f; Name = n; Genre = g; Url = u; Web = web; }
    }

    class Country
    {
        public string Code, Name;
        public Country(string c, string n) { Code = c; Name = n; }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            // Radio.exe carries Microsoft's WebView2 files inside itself, so it runs as a single file
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
                if (new System.Reflection.AssemblyName(e.Name).Name != "Microsoft.Web.WebView2.Core") return null;
                using (var st = typeof(Program).Assembly.GetManifestResourceStream("wv2core"))
                {
                    if (st == null) return null;
                    var buf = new MemoryStream(); st.CopyTo(buf);
                    return System.Reflection.Assembly.Load(buf.ToArray());
                }
            };
            // make awaits resume on the UI thread even for work started before the message loop runs
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            var app = new Application();
            app.Run(new RadioWindow());
        }
    }

    class RadioWindow : Window
    {
        // ---------- palette & type ----------
        static readonly Color BgC = Color.FromRgb(0xF4, 0xF2, 0xEE);
        static readonly Color InkC = Color.FromRgb(0x14, 0x14, 0x14);
        static readonly Color MutedC = Color.FromRgb(0x9A, 0x96, 0x8E);
        static readonly Color AccentC = Color.FromRgb(0xFF, 0x4F, 0x1A);
        static readonly Brush Ink = Frozen(InkC), Muted = Frozen(MutedC), Accent = Frozen(AccentC), Bg = Frozen(BgC);
        static readonly Brush Hairline = Frozen(Color.FromArgb(0x26, MutedC.R, MutedC.G, MutedC.B));
        static readonly Brush HoverFill = Frozen(Color.FromArgb(0x10, 0, 0, 0));
        static readonly Brush Backdrop = Frozen(Color.FromRgb(0xE7, 0xE4, 0xDE));      // full-screen stage behind the card
        static readonly Brush AmbientInk = Frozen(Color.FromRgb(0xDC, 0xD8, 0xD1));    // giant frequency on that stage
        static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        // Static Segoe UI faces (real Light / Semilight / Semibold files) + fallbacks for Ethiopic, CJK, Indic, Arabic
        static readonly FontFamily UiFont = new FontFamily("Segoe UI, Ebrima, Nyala, Yu Gothic UI, Microsoft YaHei UI, Malgun Gothic, Nirmala UI, Segoe UI Symbol");

        const double FMin = 87.5, FMax = 108.0, Px = 9.0;           // px per 0.1 MHz
        const double DesignW = 316, DesignH = 538;                   // inner layout size at 1x

        // ---------- stations ----------
        static readonly Station[] Ethiopia = {
            new Station(88.6,  "Mirt Radio",       "Online · Ethiopian music",      "https://stream.zeno.fm/akmuznguawzuv", true),
            new Station(89.4,  "Voice of Ethiopia","Online · Ethiopian music",      "https://stream.zeno.fm/hubm64kkr2zuv", true),
            new Station(90.5,  "Jano FM",          "Online · Ethiopian music",      "https://stream.zeno.fm/1cyn1as4v68uv", true),
            new Station(91.8,  "Tizita FM",        "Online · tizita & slow classics","https://stream.zeno.fm/55nlq5yzqlftv", true),
            new Station(92.7,  "Taem Radio",       "Online · music",                "https://stream.zeno.fm/ffg8htkh1k0uv", true),
            new Station(94.3,  "Ahadu Radio",      "Addis Ababa · news & talk",     "https://stream.zeno.fm/txxpndf1wwzuv", false),
            new Station(95.6,  "YeneVibe",         "Online · Amharic music",        "https://stream.zeno.fm/5mz3qqftsnhvv", true),
            new Station(96.4,  "OBN Radio",        "Oromia · Afaan Oromo & Amharic", "https://stream.zeno.fm/9kha8gxkpd0uv", true),
            new Station(97.1,  "FM Addis",         "Addis Ababa · public radio",    "https://stream.zeno.fm/7tzrhrap7yzuv", false),
            new Station(97.6,  "Tirita FM",        "Addis Ababa",                   "https://stream.zeno.fm/x751reg18zhvv", false),
            new Station(98.1,  "Fana FM",          "Addis Ababa · news & talk",     "https://stream.zeno.fm/8hxry1bwkeruv|https://stream.zeno.fm/xbtznuru7kcvv", false) { Official = "https://embed.novastream.et/-CQXfPWORVFvNvwEfKCSuOLo" },
            new Station(99.2,  "EthiOldies",       "Online · Ethiopian oldies",     "https://www.ethioldies.com/listen/ethioldies/radio.mp3", true),
            new Station(100.2, "Live Sport",       "Online · Amharic football",     "https://stream.zeno.fm/bqtruhn4q98uv", true),
            new Station(101.1, "Bisrat FM",        "Addis Ababa · talk & music",    "https://bisratfm-atunwadigital.streamguys1.com/bisratfm", false),
            new Station(102.1, "Sheger FM",        "Addis Ababa · talk & music",    "https://stream.zeno.fm/y91n1vtbaw5tv", false),
            new Station(104.7, "EBC Radio",        "Addis Ababa · national",        "https://stream.zeno.fm/2xguamap7yzuv", false),
            new Station(105.9, "Mezmur",           "Online · Orthodox hymns",       "https://stream.zeno.fm/pfaho9uockwuv", true),
            new Station(107.8, "Ethio FM",         "Addis Ababa · public radio",    "https://stream.zeno.fm/72y045deqeruv", false),
        };

        static readonly Station[] Global = {
            new Station(88.3,  "Groove Salad",   "Ambient · downtempo",  "https://ice1.somafm.com/groovesalad-128-mp3", true),
            new Station(90.1,  "KEXP",           "Seattle · indie",      "https://kexp.streamguys1.com/kexp160.aac", true),
            new Station(91.7,  "Drone Zone",     "Ambient · space",      "https://ice2.somafm.com/dronezone-128-mp3", true),
            new Station(93.5,  "Radio Paradise", "Eclectic · rock",      "https://stream.radioparadise.com/mp3-128", true),
            new Station(95.1,  "FIP",            "Paris · jazz · world", "https://icecast.radiofrance.fr/fip-midfi.mp3", true),
            new Station(96.9,  "Lush",           "Vocal · chill",        "https://ice2.somafm.com/lush-128-mp3", true),
            new Station(98.5,  "FIP Jazz",       "Paris · jazz",         "https://icecast.radiofrance.fr/fipjazz-midfi.mp3", true),
            new Station(100.3, "Secret Agent",   "Lounge · spy",         "https://ice1.somafm.com/secretagent-128-mp3", true),
            new Station(101.9, "Paradise Mellow","Mellow · acoustic",    "https://stream.radioparadise.com/mellow-128", true),
            new Station(103.7, "Indie Pop Rocks","Indie pop",            "https://ice2.somafm.com/indiepop-128-mp3", true),
            new Station(105.1, "Fluid",          "Instrumental hip-hop", "https://ice4.somafm.com/fluid-128-mp3", true),
            new Station(106.7, "Left Coast 70s", "Classic rock",         "https://ice6.somafm.com/seventies-128-mp3", true),
        };

        static readonly Country[] Pinned = { new Country("FAV", "Favorites"), new Country("ET", "Ethiopia"), new Country("GLOBAL", "Global picks") };
        static readonly Country[] AllCountries = new[] {
            new Country("ER","Eritrea"), new Country("KE","Kenya"), new Country("SO","Somalia"), new Country("DJ","Djibouti"),
            new Country("SD","Sudan"), new Country("UG","Uganda"), new Country("TZ","Tanzania"), new Country("NG","Nigeria"),
            new Country("GH","Ghana"), new Country("ZA","South Africa"), new Country("EG","Egypt"), new Country("MA","Morocco"),
            new Country("SN","Senegal"), new Country("US","United States"), new Country("CA","Canada"), new Country("GB","United Kingdom"),
            new Country("IE","Ireland"), new Country("FR","France"), new Country("DE","Germany"), new Country("IT","Italy"),
            new Country("ES","Spain"), new Country("PT","Portugal"), new Country("NL","Netherlands"), new Country("SE","Sweden"),
            new Country("TR","Turkey"), new Country("AE","United Arab Emirates"), new Country("SA","Saudi Arabia"), new Country("IL","Israel"),
            new Country("IN","India"), new Country("JP","Japan"), new Country("KR","South Korea"), new Country("CN","China"),
            new Country("AU","Australia"), new Country("BR","Brazil"), new Country("MX","Mexico"), new Country("JM","Jamaica"),
            new Country("CU","Cuba"), new Country("AR","Argentina"), new Country("CO","Colombia"),
        }.OrderBy(c => c.Name).ToArray();

        Station[] stations = Ethiopia;
        string countryCode = "ET";
        // live stations by genre, from radio-browser tags
        static readonly Country[] GenreLists = {
            new Country("TAG:jazz", "Jazz"), new Country("TAG:news", "News"), new Country("TAG:sports", "Sports"), new Country("TAG:pop", "Pop"),
            new Country("TAG:rock", "Rock"), new Country("TAG:hiphop", "Hip-hop"), new Country("TAG:classical", "Classical"), new Country("TAG:electronic", "Electronic"),
            new Country("TAG:lofi", "Lo-fi & chill"), new Country("TAG:talk", "Talk"), new Country("TAG:reggae", "Reggae"), new Country("TAG:oldies", "Oldies") };
        static readonly Country[] PodcastLists = {
            new Country("POD:TOP", "Top podcasts"), new Country("POD:1489", "News podcasts"), new Country("POD:1303", "Comedy podcasts"),
            new Country("POD:1324", "Society & culture"), new Country("POD:1318", "Tech podcasts"), new Country("POD:1321", "Business podcasts"),
            new Country("POD:1488", "True crime"), new Country("POD:1545", "Sports podcasts"), new Country("POD:1304", "Education podcasts") };
        Station pausedPodcast;   // a podcast paused mid-episode resumes where it stopped
        // ---- location (only ever used after the user says yes) ----
        bool locAsked;          // the "tune in near you?" card has been shown once
        string nearCode;        // country found from the last location lookup
        Grid locCard;
        TextBlock locTitle, locBody;
        Border locPrimary;
        TextBlock locPrimaryText, locSecondary;
        Action locPrimaryAction;
        bool locOpen;
        static readonly Geometry PinGeo = Geometry.Parse("M 12,2 C 8.1,2 5,5.1 5,9 C 5,14.2 12,22 12,22 C 12,22 19,14.2 19,9 C 19,5.1 15.9,2 12,2 Z M 12,11.5 A 2.5,2.5 0 1 1 12,6.5 A 2.5,2.5 0 1 1 12,11.5 Z");
        // ---- favorites ----
        readonly List<Station> favorites = new List<Station>();
        static readonly string FavPath = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MinimalRadio", "favorites.txt");
        static readonly Geometry HeartGeo = Geometry.Parse("M 12,21 C 12,21 2,14.5 2,8 C 2,4.7 4.6,2.5 7.4,2.5 C 9.4,2.5 11,3.7 12,5.2 C 13,3.7 14.6,2.5 16.6,2.5 C 19.4,2.5 22,4.7 22,8 C 22,14.5 12,21 12,21 Z");
        ShapePath heart;
        readonly ScaleTransform heartScale = new ScaleTransform(1, 1);
        int index = DefaultEthiopiaIndex();
        int urlAttempt;
        static int DefaultEthiopiaIndex() { return Math.Max(0, Array.FindIndex(Ethiopia, x => x.Name == "Sheger FM")); }
        int loadRequest;
        bool playing, dragging, maximized, pickerOpen;
        double visualFreq, targetFreq, dragStartX, dragStartFreq, volume = 0.7;
        Rect restoreBounds;
        // mini player: a tiny always-on-top pill
        bool mini;
        Rect miniRestore;
        double miniLeft = double.NaN, miniTop;
        Border pill;
        TextBlock miniName, miniFreq;
        Ellipse miniDot;
        ShapePath miniPlay;
        readonly WinPlayer player = new WinPlayer();
        readonly DispatcherTimer tuneDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
        readonly string settingsPath = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MinimalRadio", "settings.txt");

        Border card;
        Grid stage;
        Viewbox ambient;
        TextBlock ambientFreq;
        Roller freqRoll, ambientRoll;
        readonly ScaleTransform cardScale = new ScaleTransform(1, 1);
        TextBlock freqText, bandText, nameText, genreText, statusText, countText, chipText;
        CoreWebView2Controller web;      // hidden browser engine for stations that only stream through their official player
        HwndSource webHost;
        int webGen;
        bool webFailed;
        ShapePath chipChevron, maxIcon;
        Ellipse liveDot;
        Canvas dial, tickLayer;
        readonly TranslateTransform tickShift = new TranslateTransform();
        ShapePath playIcon;
        Rectangle volFill;
        Grid volTrack, picker;
        StackPanel pickerList;
        readonly TranslateTransform pickerShift = new TranslateTransform();

        static readonly Geometry PlayGeo = Geometry.Parse("M 2,0 L 20,11 L 2,22 Z");
        static readonly Geometry PauseGeo = Geometry.Parse("M 2,0 H 8 V 22 H 2 Z M 14,0 H 20 V 22 H 14 Z");
        static readonly Geometry MinGeo = Geometry.Parse("M 0,3 H 6");
        static readonly Geometry MaxGeo = Geometry.Parse("M 0.5,0.5 H 5.5 V 5.5 H 0.5 Z");
        static readonly Geometry RestoreGeo = Geometry.Parse("M 0.5,2 H 4 V 5.5 H 0.5 Z M 2,2 V 0.5 H 5.5 V 4 H 4");
        static readonly Geometry CloseGeo = Geometry.Parse("M 0,0 L 6,6 M 6,0 L 0,6");

        public RadioWindow()
        {
            Title = "Radio";
            Width = 372; Height = 612;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            FontFamily = UiFont;

            LoadSettings();
            Content = BuildUi();
            player.Volume = volume;
            player.AudioCategory = MediaPlayerAudioCategory.Media;

            player.MediaFailed += (s, e) => Ui(() => {
                if (!playing || stations.Length == 0) return;
                if (stations[index].Url != null && urlAttempt + 1 < stations[index].Url.Split('|').Length) { urlAttempt++; StartStream(); }   // try the station's backup feed
                else SetStatus("NO SIGNAL", false);
            });
            player.PlaybackSession.PlaybackStateChanged += (s, e) => Ui(() => {
                if (!playing) return;
                var st = player.PlaybackSession.PlaybackState;
                if (st == MediaPlaybackState.Playing) SetStatus(stations.Length > 0 && stations[index].Podcast ? "PLAYING" : "LIVE", true);
                else if (st == MediaPlaybackState.Opening || st == MediaPlaybackState.Buffering) SetStatus("TUNING", false);
            });
            player.CommandManager.PlayReceived += (s, e) => { e.Handled = true; Ui(() => { if (!playing) TogglePlay(); }); };
            player.CommandManager.PauseReceived += (s, e) => { e.Handled = true; Ui(() => { if (playing) TogglePlay(); }); };
            player.CommandManager.NextReceived += (s, e) => { e.Handled = true; Ui(() => Step(1)); };
            player.CommandManager.PreviousReceived += (s, e) => { e.Handled = true; Ui(() => Step(-1)); };
            player.CommandManager.NextBehavior.EnablingRule = MediaCommandEnablingRule.Always;
            player.CommandManager.PreviousBehavior.EnablingRule = MediaCommandEnablingRule.Always;
            tuneDelay.Tick += delegate { tuneDelay.Stop(); if (playing) StartStream(); };

            CompositionTarget.Rendering += OnFrame;
            KeyDown += OnKey;
            Closing += delegate { SaveSettings(); StopWeb(); if (web != null) web.Close(); player.Dispose(); };

            SetStatus("OFF", false);
            bool autoplay = Array.IndexOf(Environment.GetCommandLineArgs(), "--play") > 0;
            ContentRendered += delegate {
                var args = Environment.GetCommandLineArgs();
                if (Array.IndexOf(args, "--mini") > 0) ToggleMini();
                if (mini && Array.IndexOf(args, "--island-open") > 0) SetIsland(true);
                if (!mini && Array.IndexOf(args, "--picker") > 0) ShowPicker(true);
                else if (Array.IndexOf(args, "--max") > 0) ToggleMaximize();
                if (!locAsked && !mini) { locAsked = true; SaveSettings(); ShowLocCard(true); }   // asked once; "Near me" in the picker any time later
            };
            LoadCountry(countryCode, index, autoplay);
        }

        // ================= UI =================
        static string Track(string s)   // letter-spacing for small caps labels (WPF has no tracking)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++) { if (i > 0) sb.Append('\u200A'); sb.Append(s[i]); }
            return sb.ToString();
        }

        static TextBlock Label(string text, Brush fg)
        {
            return new TextBlock { Text = Track(text), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = fg, VerticalAlignment = VerticalAlignment.Center };
        }

        UIElement BuildUi()
        {
            card = new Border {
                Background = Bg, CornerRadius = new CornerRadius(24), Margin = new Thickness(14),
                Width = 344, Height = 584, LayoutTransform = cardScale,
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = 0.16 }
            };
            var root = new Grid { Width = DesignW, Height = DesignH, Margin = new Thickness(28, 20, 28, 26) };
            card.Child = new Viewbox { Stretch = Stretch.Uniform, Child = root };
            card.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                if (e.ClickCount == 2) { ToggleMaximize(); return; }
                if (!maximized && e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { }
            };

            for (int i = 0; i < 6; i++) root.RowDefinitions.Add(new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });

            // --- header: wordmark + window controls ---
            var header = new Grid();
            header.Children.Add(new TextBlock { Text = "Radio", FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 1) });
            // window controls are three little tuning knobs, each parked at a different setting
            var winBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, -5, 0) };
            ShapePath ignore;
            // minimize doesn't hide the radio: it shrinks it into the island at the top of the screen
            winBtns.Children.Add(Knob(MinGeo, -55, Ink, "Minimize to island (M)", ToggleMini, out ignore));
            winBtns.Children.Add(Knob(MaxGeo, 0, Ink, "Maximize", ToggleMaximize, out maxIcon));
            winBtns.Children.Add(Knob(CloseGeo, 55, Accent, "Close", delegate { Close(); }, out ignore));
            header.Children.Add(winBtns);
            root.Children.Add(header);

            // --- center ---
            var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(center, 2);

            var statusRow = new Grid { Margin = new Thickness(1, 18, 0, 0) };
            Grid.SetRow(statusRow, 1);
            var statusLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            liveDot = new Ellipse { Width = 7, Height = 7, Fill = Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            statusText = Label("OFF", Muted);
            statusLeft.Children.Add(liveDot); statusLeft.Children.Add(statusText);
            statusRow.Children.Add(statusLeft);
            statusRow.Children.Add(BuildCountryChip());
            root.Children.Add(statusRow);

            var freqRow = new StackPanel { Orientation = Orientation.Horizontal };
            freqText = new TextBlock { FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.Light, FontSize = 108, Foreground = Ink, Margin = new Thickness(-7, -20, 0, -16) };
            System.Windows.Documents.Typography.SetNumeralAlignment(freqText, FontNumeralAlignment.Tabular);
            freqRoll = new Roller(108, Ink) { Margin = new Thickness(-7, 0, 0, 0) };
            freqRow.Children.Add(freqRoll);   // freqText stays as the plain-text copy other code reads
            bandText = Label("FM", Accent);
            bandText.VerticalAlignment = VerticalAlignment.Top; bandText.Margin = new Thickness(8, 16, 0, 0);
            freqRow.Children.Add(bandText);
            center.Children.Add(freqRow);

            nameText = new TextBlock { FontSize = 26, FontWeight = FontWeights.SemiBold, Foreground = Ink, Margin = new Thickness(1, 14, 40, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            var nameRow = new Grid();
            nameRow.Children.Add(nameText);
            heart = new ShapePath { Data = HeartGeo, Stretch = Stretch.Uniform, Width = 21, Height = 19, StrokeThickness = 1.6, Stroke = Muted, Fill = Brushes.Transparent, StrokeLineJoin = PenLineJoin.Round,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var heartBtn = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = heart, ToolTip = "Favorite (F)",
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -6, -1),
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = heartScale };
            heartBtn.MouseEnter += delegate { heartBtn.Background = HoverFill; };
            heartBtn.MouseLeave += delegate { heartBtn.Background = Brushes.Transparent; };
            heartBtn.MouseLeftButtonDown += delegate(object s2, MouseButtonEventArgs e) { e.Handled = true; };
            heartBtn.MouseLeftButtonUp += delegate(object s2, MouseButtonEventArgs e) { e.Handled = true; ToggleFavorite(); };
            nameRow.Children.Add(heartBtn);
            center.Children.Add(nameRow);
            var genreRow = new Grid { Margin = new Thickness(1, 4, 0, 0) };
            genreText = new TextBlock { FontSize = 13.5, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 56, 0) };
            countText = new TextBlock { FontSize = 12, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            System.Windows.Documents.Typography.SetNumeralAlignment(countText, FontNumeralAlignment.Tabular);
            genreRow.Children.Add(genreText); genreRow.Children.Add(countText);
            center.Children.Add(genreRow);
            root.Children.Add(center);

            // --- dial ---
            var dialHost = new Grid { Height = 74, Margin = new Thickness(-28, 10, -28, 12), Background = Brushes.Transparent, Cursor = Cursors.SizeWE };
            Grid.SetRow(dialHost, 3);
            dial = new Canvas { ClipToBounds = true };
            var fade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            fade.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.22));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.78));
            fade.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
            dial.OpacityMask = fade;
            tickLayer = new Canvas { RenderTransform = tickShift };
            dial.Children.Add(tickLayer);
            dialHost.Children.Add(dial);
            dialHost.Children.Add(new Rectangle { Width = 2, Height = 46, Fill = Accent, RadiusX = 1, RadiusY = 1, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0), IsHitTestVisible = false });
            dialHost.SizeChanged += delegate { UpdateDial(); };
            dialHost.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                if (stations.Length == 0) return;
                dragging = true; dragStartX = e.GetPosition(dialHost).X; dragStartFreq = visualFreq;
                dialHost.CaptureMouse(); e.Handled = true;
            };
            dialHost.MouseMove += delegate(object s, MouseEventArgs e) {
                if (!dragging) return;
                double f = dragStartFreq - (e.GetPosition(dialHost).X - dragStartX) / Px * 0.1;
                visualFreq = targetFreq = Math.Max(FMin, Math.Min(FMax, f));
                UpdateDial();
            };
            dialHost.MouseLeftButtonUp += delegate {
                if (!dragging) return;
                dragging = false; dialHost.ReleaseMouseCapture();
                Tune(NearestStation(visualFreq));
            };
            dialHost.MouseWheel += delegate(object s, MouseWheelEventArgs e) { Step(e.Delta < 0 ? 1 : -1); e.Handled = true; };
            root.Children.Add(dialHost);

            // --- transport ---
            var transport = new Grid { Margin = new Thickness(0, 4, 0, 18) };
            Grid.SetRow(transport, 4);
            transport.ColumnDefinitions.Add(new ColumnDefinition());
            transport.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            transport.ColumnDefinitions.Add(new ColumnDefinition());
            var prev = Chevron("M 9,0 L 1,9 L 9,18", delegate { Step(-1); });
            prev.HorizontalAlignment = HorizontalAlignment.Right; prev.Margin = new Thickness(0, 0, 26, 0);
            var next = Chevron("M 1,0 L 9,9 L 1,18", delegate { Step(1); });
            next.HorizontalAlignment = HorizontalAlignment.Left; next.Margin = new Thickness(26, 0, 0, 0);
            Grid.SetColumn(next, 2);

            playIcon = new ShapePath { Data = PlayGeo, Fill = Bg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 0, 0) };
            var playBtn = new Border { Width = 76, Height = 76, CornerRadius = new CornerRadius(38), Background = Ink, Cursor = Cursors.Hand, Child = playIcon, RenderTransformOrigin = new Point(0.5, 0.5) };
            var scale = new ScaleTransform(1, 1);
            playBtn.RenderTransform = scale;
            playBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pop(scale, 0.92); };
            playBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pop(scale, 1); TogglePlay(); };
            playBtn.MouseLeave += delegate { Pop(scale, 1); };
            Grid.SetColumn(playBtn, 1);
            transport.Children.Add(prev); transport.Children.Add(playBtn); transport.Children.Add(next);
            root.Children.Add(transport);

            // --- volume ---
            volTrack = new Grid { Height = 18, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            Grid.SetRow(volTrack, 5);
            volTrack.Children.Add(new Rectangle { Height = 2, Fill = Hairline, VerticalAlignment = VerticalAlignment.Center });
            volFill = new Rectangle { Height = 2, Fill = Ink, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            volTrack.Children.Add(volFill);
            volTrack.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { volTrack.CaptureMouse(); SetVolumeFrom(e.GetPosition(volTrack).X); e.Handled = true; };
            volTrack.MouseMove += delegate(object s, MouseEventArgs e) { if (volTrack.IsMouseCaptured) SetVolumeFrom(e.GetPosition(volTrack).X); };
            volTrack.MouseLeftButtonUp += delegate { volTrack.ReleaseMouseCapture(); SaveSettings(); };
            volTrack.MouseWheel += delegate(object s, MouseWheelEventArgs e) { SetVolume(volume + (e.Delta > 0 ? 0.05 : -0.05)); e.Handled = true; };
            volTrack.SizeChanged += delegate { UpdateVolume(); };
            root.Children.Add(volTrack);

            // --- country picker (overlay) ---
            picker = BuildPicker();
            Grid.SetRow(picker, 2); Grid.SetRowSpan(picker, 4);
            root.Children.Add(picker);
            locCard = BuildLocCard();
            Grid.SetRow(locCard, 2); Grid.SetRowSpan(locCard, 4);
            root.Children.Add(locCard);

            // full-screen stage: when maximized the card keeps floating, centred, with the frequency huge and faint behind it
            ambientFreq = new TextBlock { FontSize = 200, FontWeight = FontWeights.Light, Foreground = AmbientInk, Text = freqText.Text };
            System.Windows.Documents.Typography.SetNumeralAlignment(ambientFreq, FontNumeralAlignment.Tabular);
            ambientRoll = new Roller(200, AmbientInk);
            ambient = new Viewbox { Stretch = Stretch.Uniform, Child = ambientRoll, Margin = new Thickness(60), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            stage = new Grid { Background = Brushes.Transparent };
            stage.Children.Add(ambient);
            stage.Children.Add(card);
            pill = BuildPill();
            stage.Children.Add(pill);
            stage.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                if (maximized && e.ClickCount == 2 && e.OriginalSource == stage) ToggleMaximize();
            };
            return stage;
        }

        FrameworkElement BuildCountryChip()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            chipText = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center };
            chipChevron = new ShapePath { Data = Geometry.Parse("M 0,0 L 4,4 L 8,0"), Stroke = Ink, StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 2, 0, 0), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(0) };
            row.Children.Add(chipText); row.Children.Add(chipChevron);
            var chip = new Border { Child = row, Padding = new Thickness(12, 5, 11, 6), CornerRadius = new CornerRadius(15), Background = HoverFill, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, -2, 0) };
            var hover = Frozen(Color.FromArgb(0x1C, 0, 0, 0));
            chip.MouseEnter += delegate { chip.Background = hover; };
            chip.MouseLeave += delegate { chip.Background = HoverFill; };
            chip.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            chip.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ShowPicker(!pickerOpen); };
            return chip;
        }

        Grid BuildPicker()
        {
            var g = new Grid { Background = Bg, Visibility = Visibility.Collapsed, RenderTransform = pickerShift, Margin = new Thickness(-28, 14, -28, -2) };
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, Padding = new Thickness(28, 0, 28, 20) };
            pickerList = new StackPanel();
            scroll.Content = pickerList;
            g.Children.Add(scroll);
            g.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            return g;
        }

        void RebuildPickerList()
        {
            pickerList.Children.Clear();
            var h0 = Label("YOURS", Muted); h0.Margin = new Thickness(0, 4, 0, 6);
            pickerList.Children.Add(h0);
            pickerList.Children.Add(CountryRow(Pinned[0], favorites.Count == 0 ? "Tap ♥ on any station to save it here" :
                favorites.Count + (favorites.Count == 1 ? " station · " : " stations · ") + string.Join(", ", favorites.Take(3).Select(f => f.Name)) + (favorites.Count > 3 ? "…" : "")));
            pickerList.Children.Add(CountryRow(new Country("NEAR", "Near me"), nearCode != null ? CountryName(nearCode) + " · from your location" : "Tune in to stations where you are"));
            var h1 = Label("FEATURED", Muted); h1.Margin = new Thickness(0, 22, 0, 6);
            pickerList.Children.Add(h1);
            pickerList.Children.Add(CountryRow(Pinned[1], Ethiopia.Length + " stations · Addis Ababa & online"));
            pickerList.Children.Add(CountryRow(Pinned[2], "Hand-picked from around the world"));
            var hg = Label("GENRES", Muted); hg.Margin = new Thickness(0, 22, 0, 6);
            pickerList.Children.Add(hg);
            pickerList.Children.Add(CountryRow(GenreLists[0], "Live stations by style, from all over the world"));
            for (int i = 1; i < GenreLists.Length; i++) pickerList.Children.Add(CountryRow(GenreLists[i], null));
            var hp = Label("PODCASTS", Muted); hp.Margin = new Thickness(0, 22, 0, 6);
            pickerList.Children.Add(hp);
            pickerList.Children.Add(CountryRow(PodcastLists[0], "The most popular shows right now · latest episodes"));
            for (int i = 1; i < PodcastLists.Length; i++) pickerList.Children.Add(CountryRow(PodcastLists[i], null));
            var h2 = Label("ALL COUNTRIES", Muted); h2.Margin = new Thickness(0, 22, 0, 6);
            pickerList.Children.Add(h2);
            foreach (var c in AllCountries) pickerList.Children.Add(CountryRow(c, null));
        }

        FrameworkElement CountryRow(Country c, string sub)
        {
            bool selected = c.Code == countryCode;
            var grid = new Grid { Margin = new Thickness(0, sub != null ? 10 : 9, 0, sub != null ? 10 : 9) };
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock { Text = c.Name, FontSize = sub != null ? 19 : 16, FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Ink });
            if (sub != null) texts.Children.Add(new TextBlock { Text = sub, FontSize = 12.5, Foreground = Muted, Margin = new Thickness(0, 2, 0, 0) });
            grid.Children.Add(texts);
            if (selected)
                grid.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = Accent, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            else if (c.Code.Length == 2)
                grid.Children.Add(new TextBlock { Text = Track(c.Code), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center });

            var row = new Border { Child = grid, Background = Brushes.Transparent, Cursor = Cursors.Hand, BorderBrush = Hairline, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 0, 2, 0) };
            row.MouseEnter += delegate { row.Background = HoverFill; };
            row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            row.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) {
                e.Handled = true; ShowPicker(false);
                if (c.Code == "NEAR") { ShowLocCard(true); return; }
                if (c.Code != countryCode) LoadCountry(c.Code, -1, false);
            };
            return row;
        }

        void ShowPicker(bool open)
        {
            pickerOpen = open;
            ((RotateTransform)chipChevron.RenderTransform).BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(open ? 180 : 0, TimeSpan.FromMilliseconds(180)));
            if (open)
            {
                RebuildPickerList();
                picker.Visibility = Visibility.Visible;
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                picker.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
                pickerShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            }
            else
            {
                var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(120));
                a.Completed += delegate { if (!pickerOpen) picker.Visibility = Visibility.Collapsed; };
                picker.BeginAnimation(OpacityProperty, a);
            }
        }

        // A tiny tuning knob: outlined with an indicator tick at rest; on hover it turns a quarter,
        // fills in (orange for close) and shows what it does.
        FrameworkElement Knob(Geometry glyphGeo, double restAngle, Brush hoverFill, string tip, Action onClick, out ShapePath glyph)
        {
            const double D = 16;
            var rotate = new RotateTransform(restAngle);
            var scale = new ScaleTransform(1, 1);
            var tg = new TransformGroup(); tg.Children.Add(scale); tg.Children.Add(rotate);

            var ring = new Ellipse { Width = D, Height = D, Stroke = Muted, StrokeThickness = 1.2, Fill = Brushes.Transparent };
            var face = new Ellipse { Width = D, Height = D, Fill = hoverFill, Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(0.4, 0.4) };
            var tick = new Rectangle { Width = 1.4, Height = 5, RadiusX = 0.7, RadiusY = 0.7, Fill = Ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2.5, 0, 0) };
            var knob = new Grid { Width = D, Height = D, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
            knob.Children.Add(face); knob.Children.Add(ring); knob.Children.Add(tick);

            var g = new ShapePath { Data = glyphGeo, Stroke = Bg, StrokeThickness = 1.3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0, IsHitTestVisible = false };
            glyph = g;

            var hit = new Grid { Width = 26, Height = 30, Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = tip };
            hit.Children.Add(knob); hit.Children.Add(g);

            Action<bool> hover = on => {
                var spring = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 };
                rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(on ? restAngle + 90 : restAngle, TimeSpan.FromMilliseconds(on ? 380 : 260)) { EasingFunction = spring });
                var faceScale = (ScaleTransform)face.RenderTransform;
                var grow = new DoubleAnimation(on ? 1 : 0.4, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                faceScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                faceScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
                face.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(180)));
                tick.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 0 : 1, TimeSpan.FromMilliseconds(140)));
                g.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(on ? 220 : 100)) { BeginTime = TimeSpan.FromMilliseconds(on ? 90 : 0) });
                ring.Stroke = on ? hoverFill : Muted;
            };
            hit.MouseEnter += delegate { hover(true); };
            hit.MouseLeave += delegate { hover(false); Pop(scale, 1); };
            hit.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pop(scale, 0.82); };
            hit.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pop(scale, 1); hover(false); onClick(); };
            return hit;
        }

        FrameworkElement Chevron(string geo, Action onClick)
        {
            var p = new ShapePath { Data = Geometry.Parse(geo), Stroke = Ink, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var b = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(24), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = p, VerticalAlignment = VerticalAlignment.Center };
            b.MouseEnter += delegate { b.Background = HoverFill; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; onClick(); };
            return b;
        }

        FrameworkElement SmallBtn(Geometry geo, bool filled, double size, Action onClick, out ShapePath glyph)
        {
            var p = new ShapePath { Data = geo, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Stretch = Stretch.Uniform };
            if (filled) { p.Fill = Bg; p.Width = size * 0.34; p.Height = size * 0.34; }
            else { p.Stroke = Ink; p.StrokeThickness = 1.6; p.StrokeStartLineCap = PenLineCap.Round; p.StrokeEndLineCap = PenLineCap.Round; p.StrokeLineJoin = PenLineJoin.Round; p.Width = size * 0.26; p.Height = size * 0.34; }
            var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = filled ? Ink : Brushes.Transparent, Cursor = Cursors.Hand, Child = p, VerticalAlignment = VerticalAlignment.Center };
            var sc = new ScaleTransform(1, 1); b.RenderTransformOrigin = new Point(0.5, 0.5); b.RenderTransform = sc;
            if (!filled) { b.MouseEnter += delegate { b.Background = HoverFill; }; b.MouseLeave += delegate { b.Background = Brushes.Transparent; Pop(sc, 1); }; }
            else b.MouseLeave += delegate { Pop(sc, 1); };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pop(sc, 0.86); };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pop(sc, 1); onClick(); };
            glyph = p;
            return b;
        }

        // ================= island (mini player) =================
        // A slim black pill at the top centre of the screen. Compact it shows the station and a little
        // equalizer; hover and it grows to show the controls.
        const double IslandW = 214, IslandH = 38, IslandOpenW = 352, IslandOpenH = 68;
        static readonly Brush IslandInk = Frozen(Color.FromRgb(0x0E, 0x0E, 0x0E));
        static readonly Brush IslandText = Frozen(Color.FromRgb(0xF4, 0xF2, 0xEE));
        static readonly Brush IslandMuted = Frozen(Color.FromRgb(0x8E, 0x8A, 0x82));
        static readonly Brush IslandHover = Frozen(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF));
        Grid islandCompact, islandFull;
        TextBlock islandName;
        Ellipse islandDot;
        readonly List<ScaleTransform> eqBars = new List<ScaleTransform>();
        readonly List<Rectangle> eqRects = new List<Rectangle>();
        bool islandOpen, eqRunning;
        readonly DispatcherTimer islandCollapse = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };

        FrameworkElement IslandBtn(Geometry geo, bool filled, double size, Action onClick, out ShapePath glyph)
        {
            var p = new ShapePath { Data = geo, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Stretch = Stretch.Uniform };
            if (filled) { p.Fill = IslandInk; p.Width = size * 0.34; p.Height = size * 0.34; }
            else { p.Stroke = IslandText; p.StrokeThickness = 1.6; p.StrokeStartLineCap = PenLineCap.Round; p.StrokeEndLineCap = PenLineCap.Round; p.StrokeLineJoin = PenLineJoin.Round; p.Width = size * 0.26; p.Height = size * 0.34; }
            var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = filled ? IslandText : Brushes.Transparent, Cursor = Cursors.Hand, Child = p, VerticalAlignment = VerticalAlignment.Center };
            var sc = new ScaleTransform(1, 1); b.RenderTransformOrigin = new Point(0.5, 0.5); b.RenderTransform = sc;
            if (!filled) { b.MouseEnter += delegate { b.Background = IslandHover; }; b.MouseLeave += delegate { b.Background = Brushes.Transparent; Pop(sc, 1); }; }
            else b.MouseLeave += delegate { Pop(sc, 1); };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pop(sc, 0.86); };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pop(sc, 1); onClick(); };
            glyph = p;
            return b;
        }

        Border BuildPill()
        {
            // compact: ● Station name ............ ▮▮▮
            islandCompact = new Grid { Margin = new Thickness(15, 0, 15, 0) };
            islandCompact.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            islandCompact.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            islandCompact.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            islandDot = new Ellipse { Width = 6, Height = 6, Fill = IslandMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0) };
            islandCompact.Children.Add(islandDot);
            islandName = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = IslandText, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(islandName, 1); islandCompact.Children.Add(islandName);
            var eq = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Height = 14, Margin = new Thickness(10, 0, 0, 0) };
            for (int i = 0; i < 4; i++)
            {
                var t = new ScaleTransform(1, 0.25);
                var bar = new Rectangle { Width = 2.6, Height = 14, RadiusX = 1.3, RadiusY = 1.3, Fill = IslandMuted, Margin = new Thickness(i == 0 ? 0 : 2.2, 0, 0, 0), RenderTransformOrigin = new Point(0.5, 1), RenderTransform = t, VerticalAlignment = VerticalAlignment.Bottom };
                eq.Children.Add(bar); eqRects.Add(bar);
                eqBars.Add(t);
            }
            Grid.SetColumn(eq, 2); islandCompact.Children.Add(eq);

            // open: ● Station / 98.1 FM · Country      ‹  ▶  ›  ⤢
            islandFull = new Grid { Margin = new Thickness(20, 0, 10, 0), Opacity = 0, IsHitTestVisible = false };
            foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto })
                islandFull.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            miniDot = new Ellipse { Width = 7, Height = 7, Fill = IslandMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 11, 0) };
            islandFull.Children.Add(miniDot);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 1) };
            miniName = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = IslandText, TextTrimming = TextTrimming.CharacterEllipsis };
            miniFreq = new TextBlock { FontSize = 10.5, Foreground = IslandMuted, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            System.Windows.Documents.Typography.SetNumeralAlignment(miniFreq, FontNumeralAlignment.Tabular);
            text.Children.Add(miniName); text.Children.Add(miniFreq);
            Grid.SetColumn(text, 1); islandFull.Children.Add(text);
            ShapePath ig;
            var prev = IslandBtn(Geometry.Parse("M 6,0 L 0,6 L 6,12"), false, 30, () => Step(-1), out ig); Grid.SetColumn(prev, 2); islandFull.Children.Add(prev);
            var play = IslandBtn(PlayGeo, true, 38, TogglePlay, out miniPlay); Grid.SetColumn(play, 3); islandFull.Children.Add(play);
            play.Margin = new Thickness(3, 0, 3, 0);
            var next = IslandBtn(Geometry.Parse("M 0,0 L 6,6 L 0,12"), false, 30, () => Step(1), out ig); Grid.SetColumn(next, 4); islandFull.Children.Add(next);
            var expand = IslandBtn(Geometry.Parse("M 0,4 V 0 H 4 M 8,4 V 8 H 4 M 0,0 L 3,3 M 8,8 L 5,5"), false, 30, ToggleMini, out ig);
            expand.ToolTip = "Full radio (M)"; expand.Margin = new Thickness(4, 0, 0, 0);
            Grid.SetColumn(expand, 5); islandFull.Children.Add(expand);

            var content = new Grid(); content.Children.Add(islandCompact); content.Children.Add(islandFull);
            var b = new Border { Width = IslandW, Height = IslandH, CornerRadius = new CornerRadius(IslandH / 2), Background = IslandInk, Child = content, ClipToBounds = true,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 0, 0), Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed, Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 4, Direction = 270, Opacity = 0.28 } };
            b.SizeChanged += delegate { b.CornerRadius = new CornerRadius(b.ActualHeight / 2); };   // true pill ends while it grows
            b.MouseEnter += delegate { islandCollapse.Stop(); SetIsland(true); };
            b.MouseLeave += delegate { islandCollapse.Stop(); islandCollapse.Start(); };
            islandCollapse.Tick += delegate { islandCollapse.Stop(); SetIsland(false); };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                if (e.ClickCount == 2) { ToggleMini(); return; }
                try { DragMove(); } catch { }
                miniLeft = Left; miniTop = Top;
            };
            return b;
        }

        void SetIsland(bool open)
        {
            if (open == islandOpen) return;
            islandOpen = open;
            var spring = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 };
            var dur = TimeSpan.FromMilliseconds(open ? 360 : 280);
            pill.BeginAnimation(WidthProperty, new DoubleAnimation(open ? IslandOpenW : IslandW, dur) { EasingFunction = spring });
            pill.BeginAnimation(HeightProperty, new DoubleAnimation(open ? IslandOpenH : IslandH, dur) { EasingFunction = spring });
            islandCompact.BeginAnimation(OpacityProperty, new DoubleAnimation(open ? 0 : 1, TimeSpan.FromMilliseconds(open ? 120 : 200)) { BeginTime = TimeSpan.FromMilliseconds(open ? 0 : 120) });
            islandFull.BeginAnimation(OpacityProperty, new DoubleAnimation(open ? 1 : 0, TimeSpan.FromMilliseconds(open ? 220 : 100)) { BeginTime = TimeSpan.FromMilliseconds(open ? 110 : 0) });
            islandFull.IsHitTestVisible = open;
        }

        void SetEqualizer(bool on)
        {
            if (on == eqRunning) return;
            eqRunning = on;
            var rnd = new Random(7);
            for (int i = 0; i < eqBars.Count; i++)
            {
                eqRects[i].Fill = on ? Accent : IslandMuted;
                if (on)
                {
                    var a = new DoubleAnimation(0.25 + 0.15 * rnd.NextDouble(), 0.75 + 0.25 * rnd.NextDouble(), TimeSpan.FromMilliseconds(260 + 90 * ((i * 3) % 4)))
                        { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                    eqBars[i].BeginAnimation(ScaleTransform.ScaleYProperty, a);
                }
                else eqBars[i].BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.25, TimeSpan.FromMilliseconds(200)));
            }
        }

        void ToggleMini()
        {
            if (!mini)
            {
                if (pickerOpen) ShowPicker(false);
                if (locOpen) CloseLocCard();
                if (maximized) ToggleMaximize();
                miniRestore = new Rect(Left, Top, Width, Height);
                card.Visibility = Visibility.Collapsed; pill.Visibility = Visibility.Visible;
                islandOpen = true; SetIsland(false);
                Width = IslandOpenW + 48; Height = IslandOpenH + 40;
                if (double.IsNaN(miniLeft))
                {
                    // dock at the top centre of the main screen, like an island
                    var wa = SystemParameters.WorkArea;
                    miniLeft = wa.Left + (wa.Width - Width) / 2; miniTop = wa.Top;
                }
                Left = miniLeft; Top = miniTop;
                Topmost = true;
                SyncMini();
            }
            else
            {
                miniLeft = Left; miniTop = Top;
                Topmost = false;
                islandCollapse.Stop();
                pill.Visibility = Visibility.Collapsed; card.Visibility = Visibility.Visible;
                Left = miniRestore.Left; Top = miniRestore.Top; Width = miniRestore.Width; Height = miniRestore.Height;
            }
            mini = !mini;
        }

        // mirror the big player's state onto the island
        void SyncMini()
        {
            if (miniName.Text != nameText.Text) { miniName.Text = nameText.Text; islandName.Text = nameText.Text; }
            string band = bandText.Text.Replace("\u200A", "").Trim();
            string f = band == "POD" ? "Podcast" : band == "WEB" ? "Web radio" : freqText.Text + " FM";
            f += " · " + chipText.Text.Replace("\u200A", "");
            if (miniFreq.Text != f) miniFreq.Text = f;
            if (miniPlay.Data != playIcon.Data) { miniPlay.Data = playIcon.Data; miniPlay.Margin = new Thickness(playIcon.Data == PlayGeo ? 2 : 0, 0, 0, 0); }
            var dotFill = liveDot.Fill == Muted ? IslandMuted : (liveDot.Fill == Ink ? IslandText : liveDot.Fill);
            if (miniDot.Fill != dotFill) { miniDot.Fill = dotFill; islandDot.Fill = dotFill; }
            if (miniDot.Opacity != liveDot.Opacity) { miniDot.Opacity = liveDot.Opacity; islandDot.Opacity = liveDot.Opacity; }
            SetEqualizer(playing && liveDot.Fill == Accent);
        }

        static void Pop(ScaleTransform t, double to)
        {
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(140)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            t.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            t.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }

        void DrawTicks()
        {
            tickLayer.Children.Clear();
            int steps = (int)Math.Round((FMax - FMin) * 10);
            for (int i = 0; i <= steps; i++)
            {
                int tenth = (int)Math.Round(FMin * 10) + i;
                bool whole = tenth % 10 == 0, half = tenth % 10 == 5;
                double h = whole ? 24 : half ? 15 : 8;
                var r = new Rectangle { Width = 1, Height = h, Fill = whole ? Ink : Muted, Opacity = whole ? 0.85 : 0.55 };
                Canvas.SetLeft(r, i * Px); Canvas.SetTop(r, 10);
                tickLayer.Children.Add(r);
                if (whole && (tenth / 10) % 2 == 0)
                {
                    var t = new TextBlock { Text = (tenth / 10).ToString(), FontSize = 10, Foreground = Muted, Width = 30, TextAlignment = TextAlignment.Center };
                    Canvas.SetLeft(t, i * Px - 15); Canvas.SetTop(t, 40);
                    tickLayer.Children.Add(t);
                }
            }
            foreach (var s in stations)
            {
                var d = new Ellipse { Width = 5, Height = 5, Fill = Ink };
                Canvas.SetLeft(d, (s.Freq - FMin) / 0.1 * Px - 2); Canvas.SetTop(d, 60);
                tickLayer.Children.Add(d);
            }
        }

        // ================= window =================
        void ToggleMaximize()
        {
            if (!maximized)
            {
                restoreBounds = new Rect(Left, Top, Width, Height);
                var handle = new WindowInteropHelper(this).Handle;
                var wa = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
                var src = PresentationSource.FromVisual(this);
                var m = src != null ? src.CompositionTarget.TransformFromDevice : Matrix.Identity;
                var tl = m.Transform(new Point(wa.Left, wa.Top));
                var br = m.Transform(new Point(wa.Right, wa.Bottom));
                Left = tl.X; Top = tl.Y; Width = br.X - tl.X; Height = br.Y - tl.Y;
                // keep the floating card; grow it a little with the screen, but never blow it up
                double k = Math.Max(1.0, Math.Min(1.6, (Height * 0.78) / 584));
                cardScale.ScaleX = cardScale.ScaleY = k;
                card.Margin = new Thickness(0);
                card.Effect = new DropShadowEffect { BlurRadius = 60, ShadowDepth = 14, Direction = 270, Opacity = 0.18 };
                stage.Background = Backdrop;
                ambientFreq.Text = freqText.Text;
                if (stations.Length == 0) ambientRoll.SetDash(); else ambientRoll.Set(visualFreq);
                ambient.Visibility = Visibility.Visible;
                maxIcon.Data = RestoreGeo;
            }
            else
            {
                Left = restoreBounds.Left; Top = restoreBounds.Top; Width = restoreBounds.Width; Height = restoreBounds.Height;
                cardScale.ScaleX = cardScale.ScaleY = 1;
                stage.Background = Brushes.Transparent;
                ambient.Visibility = Visibility.Collapsed;
                card.Margin = new Thickness(14);
                card.Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = 0.16 };
                maxIcon.Data = MaxGeo;
            }
            maximized = !maximized;
        }

        // ================= stations & countries =================
        void LoadCountry(string code, int startIndex, bool autoplay)
        {
            countryCode = code;
            chipText.Text = CountryName(code);
            int req = ++loadRequest;
            if (code == "FAV")
            {
                var list = FavoritesOnDial();
                SetStations(list, startIndex < 0 ? 0 : startIndex, autoplay);
                if (list.Length == 0) { nameText.Text = "No favorites yet"; genreText.Text = "Tap ♥ on any station to save it"; countText.Text = ""; UpdateHeart(false); }
                return;
            }
            if (code == "ET" || code == "GLOBAL")
            {
                SetStations(code == "ET" ? Ethiopia : Global, startIndex < 0 ? (code == "ET" ? DefaultEthiopiaIndex() : 0) : startIndex, autoplay);
                return;
            }
            bool pods = code.StartsWith("POD:");
            string region = pods ? PodcastRegion() : null;
            SetStations(new Station[0], 0, false);
            nameText.Text = pods ? "Finding shows…" : "Finding stations…"; genreText.Text = CountryName(code); countText.Text = "";
            ThreadPool.QueueUserWorkItem(delegate {
                List<Station> list = null;
                try { list = pods ? FetchPodcasts(code.Substring(4), region) : FetchStations(code); } catch { }
                Ui(() => {
                    if (req != loadRequest) return;
                    if (list == null || list.Count == 0)
                    {
                        nameText.Text = pods ? "No shows found" : "No stations found";
                        genreText.Text = list == null ? "Check your connection" : pods ? "Try another podcast list" : "Try another country";
                        return;
                    }
                    SetStations(list.ToArray(), startIndex < 0 ? 0 : startIndex, autoplay);
                });
            });
        }

        void SetStations(Station[] list, int start, bool autoplay)
        {
            bool wasPlaying = playing;
            stations = list;
            index = list.Length == 0 ? 0 : Math.Max(0, Math.Min(list.Length - 1, start));
            DrawTicks();
            if (list.Length == 0) { if (playing) TogglePlay(); return; }
            targetFreq = stations[index].Freq;
            if (visualFreq == 0) visualFreq = targetFreq;
            UpdateDial();   // draw the number and dial right away, even before any tuning motion
            ShowStation(true);
            SaveSettings();
            urlAttempt = 0; webFailed = false;
            if (wasPlaying) { player.Pause(); SetStatus("TUNING", false); tuneDelay.Stop(); tuneDelay.Start(); }
            else if (autoplay) TogglePlay();
        }

        static string CountryName(string code)
        {
            foreach (var c in Pinned) if (c.Code == code) return c.Name;
            foreach (var c in AllCountries) if (c.Code == code) return c.Name;
            foreach (var c in PodcastLists) if (c.Code == code) return c.Name;
            foreach (var c in GenreLists) if (c.Code == code) return c.Name;
            try { return new RegionInfo(code).EnglishName; } catch { }
            return code;
        }

        static List<Station> FetchStations(string code)
        {
            string json = null;
            foreach (var host in new[] { "de2", "fi1", "de1", "at1" })
            {
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create("https://" + host + ".api.radio-browser.info/json/stations/search?" + (code.StartsWith("TAG:") ? "tag=" + Uri.EscapeDataString(code.Substring(4)) : "countrycode=" + code) + "&hidebroken=true&order=clickcount&reverse=true&limit=80");
                    req.UserAgent = "MinimalRadio/1.0";
                    req.Timeout = 9000;
                    using (var resp = req.GetResponse())
                    using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) json = r.ReadToEnd();
                    break;
                }
                catch { }
            }
            if (json == null) return null;

            var arr = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json) as object[];
            var result = new List<Station>();
            var seen = new HashSet<string>();
            if (arr == null) return result;
            foreach (var o in arr)
            {
                var d = o as Dictionary<string, object>;
                if (d == null) continue;
                string codec = (Get(d, "codec")).ToUpperInvariant();
                if (codec != "MP3" && !codec.StartsWith("AAC")) continue;
                string url = Get(d, "url_resolved");
                if (url.Length == 0 || url.EndsWith(".m3u8")) continue;
                string name = string.Join(" ", Get(d, "name").Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries));
                if (name.Length == 0 || !seen.Add(name.ToLowerInvariant())) continue;
                if (name.Length > 28) name = name.Substring(0, 27).TrimEnd() + "…";
                var tags = Get(d, "tags").Split(',').Select(t => t.Trim()).Where(t => t.Length > 1 && t.Length < 18).Take(2).ToArray();
                string place = Get(d, "state");
                string genre = code.StartsWith("TAG:") ? Get(d, "country") : (place.Length > 0 && place.Length < 20 ? place : CountryName(code));
                if (genre.Length > 22) genre = Get(d, "countrycode");
                if (tags.Length > 0) genre += " · " + string.Join(" · ", tags);
                result.Add(new Station(0, name, genre, url, true));
                if (result.Count >= 24) break;
            }
            // spread across the dial
            for (int i = 0; i < result.Count; i++)
                result[i].Freq = result.Count == 1 ? 98.0 : Math.Round(88.1 + i * (19.6 / (result.Count - 1)), 1);
            return result;
        }

        // ================= podcasts =================
        // Shows come from Apple's free public podcast charts; episodes come straight from each show's public RSS feed.
        string PodcastRegion()
        {
            string cc = nearCode;
            if (cc == null) { try { cc = RegionInfo.CurrentRegion.TwoLetterISORegionName; } catch { } }
            return string.IsNullOrEmpty(cc) || cc.Length != 2 ? "us" : cc.ToLowerInvariant();
        }

        static string Fetch(string url)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "WindowsMinimalRadio/1.4 (+https://github.com/mrbeki-f/windows-minimal-radio)";
            req.Timeout = 12000;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var resp = req.GetResponse())
            using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return r.ReadToEnd();
        }

        static List<Station> FetchPodcasts(string genre, string region)
        {
            // your country's chart first; small charts are topped up with the US chart
            List<Station> list = null;
            foreach (var cc in region == "us" ? new[] { "us" } : new[] { region, "us" })
            {
                List<Station> part = null;
                try { part = FetchPodcastChart(genre, cc); } catch { }
                if (part == null) continue;
                if (list == null) list = new List<Station>();
                foreach (var st in part)
                    if (list.Count < 24 && !list.Any(x => x.Feed == st.Feed || x.Name == st.Name)) list.Add(st);
                if (list.Count >= 24) break;
            }
            if (list != null)
                for (int i = 0; i < list.Count; i++)
                    list[i].Freq = list.Count == 1 ? 98.0 : Math.Round(88.1 + i * (19.6 / (list.Count - 1)), 1);
            return list;
        }

        static List<Station> FetchPodcastChart(string genre, string cc)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string chart = Fetch("https://itunes.apple.com/" + cc + "/rss/toppodcasts/limit=30" + (genre == "TOP" ? "" : "/genre=" + genre) + "/json");
            var feed = ((Dictionary<string, object>)js.DeserializeObject(chart))["feed"] as Dictionary<string, object>;
            object entriesObj;
            if (feed == null || !feed.TryGetValue("entry", out entriesObj)) return new List<Station>();
            var entries = entriesObj as object[] ?? new object[] { entriesObj };
            var ids = new List<string>();
            foreach (Dictionary<string, object> e in entries.OfType<Dictionary<string, object>>())
            {
                try { ids.Add((string)((Dictionary<string, object>)((Dictionary<string, object>)e["id"])["attributes"])["im:id"]); } catch { }
            }
            if (ids.Count == 0) return new List<Station>();
            var look = (Dictionary<string, object>)js.DeserializeObject(Fetch("https://itunes.apple.com/lookup?entity=podcast&id=" + string.Join(",", ids)));
            var byId = new Dictionary<string, Dictionary<string, object>>();
            foreach (var r in ((object[])look["results"]).OfType<Dictionary<string, object>>()) byId[Get(r, "collectionId")] = r;
            var result = new List<Station>();
            foreach (var id in ids)
            {
                Dictionary<string, object> r;
                if (!byId.TryGetValue(id, out r)) continue;
                string feedUrl = Get(r, "feedUrl");
                if (feedUrl.Length == 0) continue;
                string name = Get(r, "collectionName");
                if (name.Length > 28) name = name.Substring(0, 27).TrimEnd() + "…";
                result.Add(new Station(0, name, Get(r, "artistName"), null, true) { Feed = feedUrl });
                if (result.Count >= 24) break;
            }
            for (int i = 0; i < result.Count; i++)
                result[i].Freq = result.Count == 1 ? 98.0 : Math.Round(88.1 + i * (19.6 / (result.Count - 1)), 1);
            return result;
        }

        // newest episode with an audio file: { url, title }
        static string[] LatestEpisode(string feedUrl)
        {
            var doc = new XmlDocument { XmlResolver = null };
            doc.LoadXml(Fetch(feedUrl));
            foreach (XmlNode item in doc.SelectNodes("/rss/channel/item"))
            {
                var enc = item.SelectSingleNode("enclosure") as XmlElement;
                if (enc == null) continue;
                string url = enc.GetAttribute("url"), type = enc.GetAttribute("type");
                if (url.Length == 0 || (type.Length > 0 && !type.StartsWith("audio"))) continue;
                var t = item.SelectSingleNode("title");
                return new[] { url, t != null ? t.InnerText.Trim() : "" };
            }
            return null;
        }

        void ResolveEpisode(Station s)
        {
            SetStatus("TUNING", false);
            ThreadPool.QueueUserWorkItem(delegate {
                string[] ep = null;
                try { ep = LatestEpisode(s.Feed); } catch { }
                Ui(() => {
                    if (ep == null) { if (playing && stations.Length > 0 && stations[index] == s) SetStatus("NO EPISODE", false); return; }
                    s.Url = ep[0]; s.Episode = ep[1];
                    if (stations.Length > 0 && stations[index] == s) { genreText.Text = EpisodeLine(s); if (playing) StartStream(); }
                });
            });
        }

        static string EpisodeLine(Station s) { return s.Episode != null ? "Latest · " + s.Episode : s.Genre; }

        static string Get(Dictionary<string, object> d, string k)
        {
            object v;
            return d.TryGetValue(k, out v) && v != null ? v.ToString().Trim() : "";
        }

        // ================= behaviour =================
        void OnFrame(object sender, EventArgs e)
        {
            if (mini) SyncMini();
            if (dragging || stations.Length == 0) return;
            double diff = targetFreq - visualFreq;
            if (Math.Abs(diff) < 0.0005) { if (visualFreq != targetFreq) { visualFreq = targetFreq; UpdateDial(); } return; }
            visualFreq += diff * 0.16;
            UpdateDial();
        }

        void UpdateDial()
        {
            if (dial == null) return;
            tickShift.X = dial.ActualWidth / 2 - (visualFreq - FMin) / 0.1 * Px;
            freqText.Text = stations.Length == 0 ? "—" : visualFreq.ToString("0.0", CultureInfo.InvariantCulture);
            if (stations.Length == 0) freqRoll.SetDash(); else freqRoll.Set(visualFreq);
            if (maximized) { ambientFreq.Text = freqText.Text; if (stations.Length == 0) ambientRoll.SetDash(); else ambientRoll.Set(visualFreq); }
        }

        int NearestStation(double f)
        {
            int best = 0;
            for (int i = 1; i < stations.Length; i++)
                if (Math.Abs(stations[i].Freq - f) < Math.Abs(stations[best].Freq - f)) best = i;
            return best;
        }

        void Step(int dir) { if (stations.Length > 0) Tune((index + dir + stations.Length) % stations.Length); }

        void Tune(int i)
        {
            if (stations.Length == 0) return;
            urlAttempt = 0; webFailed = false;
            bool changed = i != index;
            index = i;
            targetFreq = stations[i].Freq;
            ShowStation(changed);
            SaveSettings();
            if (playing && changed)
            {
                player.Pause();
                SetStatus("TUNING", false);
                tuneDelay.Stop(); tuneDelay.Start();
            }
        }

        void ShowStation(bool animate)
        {
            var s = stations[index];
            nameText.Text = s.Name;
            genreText.Text = EpisodeLine(s);
            bandText.Text = Track(s.Podcast ? "POD" : s.Web ? "WEB" : "FM");
            countText.Text = (index + 1).ToString("00") + " / " + stations.Length.ToString("00");
            UpdateHeart(false);
            if (animate)
            {
                var a = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(260));
                nameText.BeginAnimation(OpacityProperty, a);
                genreText.BeginAnimation(OpacityProperty, a);
            }
        }

        void TogglePlay()
        {
            if (!playing && stations.Length == 0) return;
            urlAttempt = 0; webFailed = false;
            playing = !playing;
            Log("TogglePlay -> " + playing + "\n" + Environment.StackTrace);
            playIcon.Data = playing ? PauseGeo : PlayGeo;
            playIcon.Margin = new Thickness(playing ? 0 : 3, 0, 0, 0);
            var cur = stations.Length > 0 ? stations[index] : null;
            if (playing)
            {
                // a paused podcast carries on from where it stopped
                if (cur != null && cur == pausedPodcast && player.Source != null) { pausedPodcast = null; player.Play(); }
                else StartStream();
            }
            else if (cur != null && cur.Podcast && player.Source != null && player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing)
            {
                tuneDelay.Stop(); player.Pause(); pausedPodcast = cur; SetStatus("PAUSED", false);
            }
            else { tuneDelay.Stop(); player.Pause(); player.Source = null; StopWeb(); SetStatus("OFF", false); }
        }

        void StartStream()
        {
            StopWeb();
            SetStatus("TUNING", false);
            var s = stations[index];
            pausedPodcast = null;
            if (s.Official != null && !webFailed) { player.Pause(); player.Source = null; StartWeb(s); return; }
            if (s.Podcast && s.Url == null) { player.Pause(); player.Source = null; ResolveEpisode(s); return; }
            var urls = s.Url.Split('|');
            var item = new MediaPlaybackItem(MediaSource.CreateFromUri(new Uri(urls[Math.Min(urlAttempt, urls.Length - 1)])));
            var props = item.GetDisplayProperties();
            props.Type = Windows.Media.MediaPlaybackType.Music;
            props.MusicProperties.Title = s.Name;
            props.MusicProperties.Artist = s.Podcast ? (s.Episode ?? s.Genre) : (s.Web ? "" : s.Freq.ToString("0.0", CultureInfo.InvariantCulture) + " FM · ") + s.Genre;
            item.ApplyDisplayProperties(props);
            player.Volume = volume;
            player.Source = item;
            player.Play();
        }

        void Ui(Action a) { Dispatcher.BeginInvoke(a); }

        static readonly bool Debug = Array.IndexOf(Environment.GetCommandLineArgs(), "--debug") > 0;
        static void Log(string m)
        {
            if (!Debug) return;
            try { File.AppendAllText(IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MinimalRadio", "debug.log"), DateTime.Now.ToString("HH:mm:ss.fff") + "  " + m + Environment.NewLine); } catch { }
        }

        // ---- official web players (e.g. Fana), played by a hidden WebView2 inside the app ----
        async Task EnsureWeb()
        {
            if (web != null) return;
            string data = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MinimalRadio", "webview");
            if (!File.Exists(IOPath.Combine(AppDomain.CurrentDomain.BaseDirectory, "WebView2Loader.dll")))
            {
                // unpack the native loader that is embedded in Radio.exe
                string bin = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MinimalRadio", "bin");
                string dll = IOPath.Combine(bin, "WebView2Loader.dll");
                using (var st = typeof(Program).Assembly.GetManifestResourceStream("wv2loader"))
                {
                    if (st != null && (!File.Exists(dll) || new FileInfo(dll).Length != st.Length))
                    {
                        Directory.CreateDirectory(bin);
                        using (var f = File.Create(dll)) st.CopyTo(f);
                    }
                }
                CoreWebView2Environment.SetLoaderDllFolderPath(bin);
            }
            var env = await CoreWebView2Environment.CreateAsync(null, data, new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
            // an off-screen host window that is never shown
            webHost = new HwndSource(new HwndSourceParameters("RadioWebHost") { Width = 480, Height = 320, WindowStyle = unchecked((int)0x80000000) });
            web = await env.CreateCoreWebView2ControllerAsync(webHost.Handle);
            web.IsVisible = true;   // "visible" inside a window nobody can see, so the page never throttles playback
            web.CoreWebView2.Settings.AreDevToolsEnabled = false;
        }

        string WebScript()
        {
            return "(function(){var v=document.querySelector('video,audio');if(!v)return 'none';v.muted=false;v.volume=" +
                   volume.ToString("0.00", CultureInfo.InvariantCulture) +
                   ";if(v.paused){var p=v.play();if(p&&p.catch)p.catch(function(){});return 'starting';}" +
                   "return (v.currentTime>0&&v.readyState>2)?'playing':'buffering';})()";
        }

        async void StartWeb(Station s)
        {
            int gen = ++webGen;
            bool everPlayed = false;
            try
            {
                await EnsureWeb();
                if (gen != webGen) return;
                web.CoreWebView2.Navigate(s.Official);
                DateTime started = DateTime.Now, lastGood = DateTime.Now;
                while (gen == webGen)
                {
                    await Task.Delay(everPlayed ? 2000 : 500);
                    if (gen != webGen) return;
                    string r = await web.CoreWebView2.ExecuteScriptAsync(WebScript());
                    Log("web: " + r + "  url=" + web.CoreWebView2.Source);
                    if (gen != webGen) return;
                    if (r == "\"playing\"") { everPlayed = true; lastGood = DateTime.Now; SetStatus("LIVE", true); }
                    else if (everPlayed) { SetStatus("TUNING", false); if ((DateTime.Now - lastGood).TotalSeconds > 30) break; }
                    else if ((DateTime.Now - started).TotalSeconds > 25) break;
                }
            }
            catch (Exception ex) { Log("web error: " + ex); }
            Log("web loop ended gen=" + gen + "/" + webGen + " playing=" + playing);
            if (gen != webGen || !playing) return;
            // official player didn't come up: fall back to the station's direct feeds
            webFailed = true; urlAttempt = 0;
            StartStream();
        }

        void StopWeb()
        {
            webGen++;
            if (web == null) return;
            try { web.CoreWebView2.Navigate("about:blank"); } catch { }
        }

        void SetStatus(string text, bool live)
        {
            Log("status " + text);
            statusText.Text = Track(text);
            statusText.Foreground = live ? Ink : Muted;
            liveDot.Fill = live ? Accent : (text == "TUNING" ? Ink : Muted);
            if (live || text == "TUNING")
            {
                var a = new DoubleAnimation(1.0, 0.2, TimeSpan.FromMilliseconds(live ? 900 : 380)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
                liveDot.BeginAnimation(OpacityProperty, a);
            }
            else { liveDot.BeginAnimation(OpacityProperty, null); liveDot.Opacity = 1; }
        }

        void SetVolumeFrom(double x) { if (volTrack.ActualWidth > 0) SetVolume(x / volTrack.ActualWidth); }

        void SetVolume(double v)
        {
            volume = Math.Max(0, Math.Min(1, v));
            player.Volume = volume;
            if (web != null) { try { web.CoreWebView2.ExecuteScriptAsync("(function(){var v=document.querySelector('video,audio');if(v)v.volume=" + volume.ToString("0.00", CultureInfo.InvariantCulture) + ";})()"); } catch { } }
            UpdateVolume();
        }

        void UpdateVolume() { if (volTrack != null) volFill.Width = volTrack.ActualWidth * volume; }

        void OnKey(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Space: case Key.Enter: if (!pickerOpen) TogglePlay(); break;
                case Key.Left: Step(-1); break;
                case Key.Right: Step(1); break;
                case Key.Up: if (pickerOpen) return; SetVolume(volume + 0.05); SaveSettings(); break;
                case Key.Down: if (pickerOpen) return; SetVolume(volume - 0.05); SaveSettings(); break;
                case Key.C: if (!mini) ShowPicker(!pickerOpen); break;
                case Key.F: ToggleFavorite(); break;
                case Key.F11: if (!mini) ToggleMaximize(); break;
                case Key.M: ToggleMini(); break;
                case Key.Escape: if (locOpen) CloseLocCard(); else if (pickerOpen) ShowPicker(false); else if (mini) ToggleMini(); else if (maximized) ToggleMaximize(); else ToggleMini(); break;
                default: return;
            }
            e.Handled = true;
        }

        bool IsFavorite(Station s)
        {
            foreach (var f in favorites) if (f.Name == s.Name && f.Key == s.Key) return true;
            return false;
        }

        void ToggleFavorite()
        {
            if (stations.Length == 0) return;
            var s = stations[index];
            int at = favorites.FindIndex(f => f.Name == s.Name && f.Key == s.Key);
            if (at >= 0) favorites.RemoveAt(at); else favorites.Add(s);
            SaveFavorites();
            UpdateHeart(true);
            if (pickerOpen) RebuildPickerList();
        }

        void UpdateHeart(bool animate)
        {
            bool fav = stations.Length > 0 && IsFavorite(stations[index]);
            heart.Fill = fav ? Accent : Brushes.Transparent;
            heart.Stroke = fav ? Accent : Muted;
            heart.Visibility = stations.Length > 0 ? Visibility.Visible : Visibility.Hidden;
            if (animate)
            {
                var pop = new DoubleAnimation(fav ? 1.35 : 0.8, 1, TimeSpan.FromMilliseconds(fav ? 420 : 240)) { EasingFunction = new ElasticEase { Oscillations = 1, Springiness = 4 } };
                if (!fav) pop.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                heartScale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
                heartScale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
            }
        }

        // favorites keep their real frequencies; two on the same spot are nudged apart so the dial stays readable
        Station[] FavoritesOnDial()
        {
            var sorted = favorites.OrderBy(f => f.Freq).ToList();
            var outList = new List<Station>();
            double last = 0;
            foreach (var f in sorted)
            {
                double fr = Math.Max(f.Freq, last + 0.2);
                if (fr > 107.9) fr = 107.9;
                outList.Add(new Station(fr, f.Name, f.Genre, f.Url, f.Web) { Official = f.Official, Feed = f.Feed, Episode = f.Episode });
                last = fr;
            }
            return outList.ToArray();
        }

        void LoadFavorites()
        {
            try
            {
                foreach (var line in File.ReadAllLines(FavPath))
                {
                    var p = line.Split('\t');
                    if (p.Length < 5) continue;
                    var st = new Station(double.Parse(p[1], CultureInfo.InvariantCulture), p[0], p[2], p[3], p[4] == "1");
                    if (p.Length > 5 && p[5].Length > 0) st.Official = p[5];
                    if (p.Length > 6 && p[6].Length > 0) { st.Feed = p[6]; st.Url = null; }   // podcasts always play their newest episode
                    favorites.Add(st);
                }
            }
            catch { }
        }

        void SaveFavorites()
        {
            try
            {
                Directory.CreateDirectory(IOPath.GetDirectoryName(FavPath));
                File.WriteAllLines(FavPath, favorites.Select(f => string.Join("\t", new[] {
                    f.Name, f.Freq.ToString("0.0", CultureInfo.InvariantCulture), f.Genre, f.Podcast ? "" : f.Url, f.Web ? "1" : "0", f.Official ?? "", f.Feed ?? "" })).ToArray());
            }
            catch { }
        }

        // ================= location =================
        Grid BuildLocCard()
        {
            var g = new Grid { Background = Bg, Visibility = Visibility.Collapsed, Margin = new Thickness(-28, 14, -28, -2) };
            g.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            var st = new StackPanel { Margin = new Thickness(28, 46, 28, 0) };
            var pinBg = new Border { Width = 52, Height = 52, CornerRadius = new CornerRadius(26), Background = Frozen(Color.FromArgb(0x1F, AccentC.R, AccentC.G, AccentC.B)), HorizontalAlignment = HorizontalAlignment.Left,
                Child = new ShapePath { Data = PinGeo, Stroke = Accent, StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round, Stretch = Stretch.Uniform, Width = 18, Height = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            st.Children.Add(pinBg);
            locTitle = new TextBlock { FontSize = 24, FontWeight = FontWeights.SemiBold, Foreground = Ink, Margin = new Thickness(0, 22, 0, 0), TextWrapping = TextWrapping.Wrap };
            locBody = new TextBlock { FontSize = 14, Foreground = Muted, Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap, LineHeight = 21 };
            st.Children.Add(locTitle); st.Children.Add(locBody);
            locPrimaryText = new TextBlock { FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = Bg, HorizontalAlignment = HorizontalAlignment.Center };
            locPrimary = new Border { Background = Ink, CornerRadius = new CornerRadius(24), Height = 48, Margin = new Thickness(0, 30, 0, 0), Cursor = Cursors.Hand, Child = locPrimaryText };
            locPrimaryText.VerticalAlignment = VerticalAlignment.Center;
            var sc = new ScaleTransform(1, 1); locPrimary.RenderTransformOrigin = new Point(0.5, 0.5); locPrimary.RenderTransform = sc;
            locPrimary.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pop(sc, 0.96); };
            locPrimary.MouseLeave += delegate { Pop(sc, 1); };
            locPrimary.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pop(sc, 1); if (locPrimaryAction != null) locPrimaryAction(); };
            st.Children.Add(locPrimary);
            locSecondary = new TextBlock { Text = "Not now", FontSize = 14, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0), Padding = new Thickness(12, 4, 12, 4), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            locSecondary.MouseEnter += delegate { locSecondary.Foreground = Ink; };
            locSecondary.MouseLeave += delegate { locSecondary.Foreground = Muted; };
            locSecondary.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; CloseLocCard(); };
            st.Children.Add(locSecondary);
            g.Children.Add(st);
            return g;
        }

        void SetLoc(string title, string body, string primary, Action action, bool showSecondary)
        {
            locTitle.Text = title; locBody.Text = body;
            locPrimary.Visibility = primary != null ? Visibility.Visible : Visibility.Collapsed;
            locPrimaryText.Text = primary ?? "";
            locPrimaryAction = action;
            locSecondary.Visibility = showSecondary ? Visibility.Visible : Visibility.Collapsed;
        }

        void ShowLocCard(bool ask)
        {
            if (pickerOpen) ShowPicker(false);
            locOpen = true;
            SetLoc("Tune in near you?",
                   "Radio can use your location to find stations from where you are. It's only used when you choose, and only your country is kept.",
                   "Use my location", FindMe, true);
            locCard.Visibility = Visibility.Visible;
            locCard.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
        }

        void CloseLocCard()
        {
            locOpen = false;
            locCard.Visibility = Visibility.Collapsed;
        }

        async void FindMe()
        {
            SetLoc("Finding you…", "Asking Windows for your location.", null, null, false);
            string code = null;
            string problem = null;
            try
            {
                var access = await AsTask(Geolocator.RequestAccessAsync());
                if (access != GeolocationAccessStatus.Allowed) problem = "denied";
                else
                {
                    var pos = await AsTask(new Geolocator { DesiredAccuracy = PositionAccuracy.Default }.GetGeopositionAsync(TimeSpan.FromMinutes(30), TimeSpan.FromSeconds(20)));
                    double lat = pos.Coordinate.Point.Position.Latitude, lon = pos.Coordinate.Point.Position.Longitude;
                    SetLoc("Finding you…", "Looking up your country.", null, null, false);
                    code = await Task.Run(() => CountryFromPosition(lat, lon));
                    if (code == null) problem = "lookup";
                }
            }
            catch (UnauthorizedAccessException) { problem = "denied"; }
            catch { problem = "position"; }
            if (!locOpen) return;   // closed while waiting
            if (problem == "denied")
            {
                SetLoc("Location is off", "Windows isn't sharing your location with apps. Turn on Location and \"Let desktop apps access your location\" in Settings, then try again.",
                       "Open location settings", () => { try { System.Diagnostics.Process.Start("ms-settings:privacy-location"); } catch { } SetLoc("Location is off", "When it's on, come back and try again.", "Try again", FindMe, true); }, true);
                return;
            }
            if (problem != null)
            {
                SetLoc("Couldn't find you", problem == "lookup" ? "Check your internet connection and try again." : "Windows couldn't get your location right now. Try again in a moment.", "Try again", FindMe, true);
                return;
            }
            nearCode = code;
            SaveSettings();
            SetLoc("You're in " + CountryName(code), "Tuning in to local stations…", null, null, false);
            await Task.Delay(1100);
            if (!locOpen) return;
            CloseLocCard();
            LoadCountry(code, -1, true);
        }

        static Task<T> AsTask<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            var tcs = new TaskCompletionSource<T>();
            op.Completed = (o, st) => {
                if (st == Windows.Foundation.AsyncStatus.Completed) tcs.TrySetResult(o.GetResults());
                else if (st == Windows.Foundation.AsyncStatus.Error) tcs.TrySetException(o.ErrorCode);
                else tcs.TrySetCanceled();
            };
            return tcs.Task;
        }

        // Turns a position into a country code. Coordinates are rounded to about 1 km before they leave this PC.
        static string CountryFromPosition(double lat, double lon)
        {
            string la = Math.Round(lat, 2).ToString(CultureInfo.InvariantCulture), lo = Math.Round(lon, 2).ToString(CultureInfo.InvariantCulture);
            var tries = new[] {
                "https://api.bigdatacloud.net/data/reverse-geocode-client?latitude=" + la + "&longitude=" + lo + "&localityLanguage=en",
                "https://nominatim.openstreetmap.org/reverse?format=jsonv2&zoom=3&lat=" + la + "&lon=" + lo
            };
            foreach (var url in tries)
            {
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.UserAgent = "WindowsMinimalRadio/1.3 (+https://github.com/mrbeki-f/windows-minimal-radio)";
                    req.Timeout = 9000;
                    string json;
                    using (var resp = req.GetResponse())
                    using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) json = r.ReadToEnd();
                    var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                    object cc;
                    if (d.TryGetValue("countryCode", out cc) && cc is string && ((string)cc).Length == 2) return ((string)cc).ToUpperInvariant();
                    object addr;
                    if (d.TryGetValue("address", out addr) && addr is Dictionary<string, object>)
                    {
                        var a = (Dictionary<string, object>)addr;
                        if (a.TryGetValue("country_code", out cc) && cc is string && ((string)cc).Length == 2) return ((string)cc).ToUpperInvariant();
                    }
                }
                catch { }
            }
            return null;
        }

        void LoadSettings()
        {
            LoadFavorites();
            try
            {
                var parts = File.ReadAllText(settingsPath).Split('|');
                if (parts.Length >= 3)
                {
                    countryCode = parts[0];
                    index = int.Parse(parts[1], CultureInfo.InvariantCulture);
                    volume = Math.Max(0, Math.Min(1, double.Parse(parts[2], CultureInfo.InvariantCulture)));
                    if (parts.Length >= 4) locAsked = parts[3] == "1";
                    if (parts.Length >= 5 && parts[4].Length == 2) nearCode = parts[4];
                }
                // older settings files (index|volume) are ignored: start on Ethiopia
            }
            catch { }
        }

        void SaveSettings()
        {
            try
            {
                Directory.CreateDirectory(IOPath.GetDirectoryName(settingsPath));
                File.WriteAllText(settingsPath, countryCode + "|" + index.ToString(CultureInfo.InvariantCulture) + "|" + volume.ToString(CultureInfo.InvariantCulture) + "|" + (locAsked ? "1" : "0") + "|" + (nearCode ?? ""));
            }
            catch { }
        }
    }

    // A frequency readout whose digits roll into place like an odometer / picker wheel.
    // Each column is driven by the continuous value, so tuning up rolls digits up and tuning down rolls them down.
    class Roller : StackPanel
    {
        const int Cols = 4;                       // columns: hundreds, tens, ones (MHz) and tenths
        readonly double lh, top, cw;
        readonly Canvas[] col = new Canvas[Cols];
        readonly TextBlock[] cur = new TextBlock[Cols], nxt = new TextBlock[Cols];
        readonly TextBlock dash;
        double last = double.NaN;

        public Roller(double size, Brush ink)
        {
            Orientation = Orientation.Horizontal;
            lh = size; top = -size * 0.185;
            var ff = new FontFamily("Segoe UI");
            var tf = new Typeface(ff, FontStyles.Normal, FontWeights.Light, FontStretches.Normal);
            Func<string, double> w = t => new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, size, Brushes.Black).WidthIncludingTrailingWhitespace;
            cw = Enumerable.Range(0, 10).Max(d => w(d.ToString()));
            Func<TextBlock> mk = () => new TextBlock { FontFamily = ff, FontWeight = FontWeights.Light, FontSize = size, Foreground = ink, Width = cw, TextAlignment = TextAlignment.Center };
            for (int i = 0; i < Cols; i++)
            {
                col[i] = new Canvas { Width = cw, Height = lh, ClipToBounds = true };
                cur[i] = mk(); nxt[i] = mk();
                col[i].Children.Add(cur[i]); col[i].Children.Add(nxt[i]);
                Children.Add(col[i]);
                if (i == 2)
                {
                    var dot = mk(); dot.Text = "."; dot.Width = double.NaN;
                    var dc = new Canvas { Width = w("."), Height = lh, ClipToBounds = true };
                    Canvas.SetTop(dot, top); dc.Children.Add(dot); Children.Add(dc);
                }
            }
            dash = mk(); dash.Text = "\u2014"; dash.Width = double.NaN; dash.Margin = new Thickness(0, top, 0, 0); dash.Height = lh - top; dash.Visibility = Visibility.Collapsed;
            Children.Add(dash);
            Height = lh;
        }

        public void SetDash()
        {
            if (double.IsNaN(last) && dash.Visibility == Visibility.Visible) return;
            last = double.NaN;
            foreach (UIElement c in Children) c.Visibility = c == dash ? Visibility.Visible : Visibility.Collapsed;
        }

        public void Set(double value)
        {
            double t = Math.Round(value * 10, 4);      // value in tenths, e.g. 969.42
            if (t == last) return;
            if (double.IsNaN(last)) foreach (UIElement c in Children) c.Visibility = c == dash ? Visibility.Collapsed : Visibility.Visible;
            last = t;
            double whole = Math.Floor(t), frac0 = t - whole;
            long n = (long)whole;
            col[0].Visibility = t >= 990 ? Visibility.Visible : Visibility.Collapsed;   // the leading 1 appears from 99.0 up
            long weight = 1;
            for (int i = Cols - 1; i >= 0; i--)
            {
                long below = n % weight;                                  // digits to the right of this column
                bool carry = below == weight - 1;                         // they're all 9s: this column rolls with the last one
                double f = (i == Cols - 1 || carry) ? frac0 : 0;
                long d = (n / weight) % 10, dn = (d + 1) % 10;
                cur[i].Text = Digit(i, d, n / weight); nxt[i].Text = Digit(i, dn, n / weight + 1);
                double off = f * lh;
                Canvas.SetTop(cur[i], top - off);
                Canvas.SetTop(nxt[i], top + lh - off);
                cur[i].Opacity = 1 - f * 0.85;
                nxt[i].Opacity = 0.15 + f * 0.85;
                weight *= 10;
            }
        }

        static string Digit(int column, long d, long whole) { return column == 0 && whole % 10 == 0 ? "" : d.ToString(); }
    }
}
