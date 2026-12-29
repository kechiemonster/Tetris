using System;
using System.Collections.Generic;
using System.Globalization;
using Windows.Gaming.Input;
using Windows.Storage;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Shapes;

namespace CaptainFroguHomebrewHub
{
    /// <summary>
    /// Eén pagina met panelen: bibliotheek, controller-tester,
    /// daily quest en installatie-hulp. Controller-eerst ontworpen.
    ///
    /// Eerlijke grens: door de UWP-sandbox kan deze hub andere
    /// Dev Mode-apps of ROMs niet starten en de Xbox-opslag niet
    /// scannen. Dat staat ook zo in de UI; starten gaat via Dev Home.
    /// </summary>
    public sealed partial class MainPage : Page
    {
        private readonly DispatcherTimer _controllerTimer;
        private readonly DispatcherTimer _gameTimer;
        private bool _eventsHooked;
        private readonly Random _random = new Random();

        // Reactiespel
        private int _reactionState; // 0 klaar, 1 wachten, 2 nu drukken
        private DateTime _reactionReadyAt;
        private DateTime _reactionShownAt;

        // Lelieblad-springen
        private readonly List<Ellipse> _lilyPads = new List<Ellipse>();
        private int _lilyHighlight;
        private int _lilyGolden;
        private int _lilyScore;
        private int _lilyLives;
        private bool _lilyRunning;
        private DateTime _lilyNextMove;

        // Geheugenspel
        private readonly List<int> _memorySequence = new List<int>();
        private int _memoryInputIndex;
        private bool _memoryShowing;
        private bool _memoryAccepting;

        // Eigen bibliotheek-items van de gebruiker.
        private sealed class HomebrewEntry
        {
            public string Id;
            public string Title;
            public string Type;
            public string Note;
        }

        private static readonly string[] EntryTypes =
        {
            "GBA-homebrew",
            "Xbox-homebrew",
            "Emulator"
        };

        private readonly List<HomebrewEntry> _userEntries = new List<HomebrewEntry>();
        private int _entryTypeIndex;

        private static readonly string[] QuestTitles =
        {
            "Kikkerkoor",
            "Grote sprong",
            "Blad als boot",
            "Vliegjes vangen",
            "Regendans",
            "Groene speurtocht",
            "Plonsrecord",
            "Sterrenkijker",
            "Snelle pootjes",
            "Verstoppertje",
            "Kwaak-karaoke",
            "Moerasmarathon",
            "Leliespringen",
            "Avondkwaak"
        };

        private static readonly string[] QuestDescriptions =
        {
            "Kwaak drie keer hardop mee met Captain Frogu en maak er een klein koortje van.",
            "Spring tien keer zo hoog als je kunt, als een kikker die naar een lelie springt.",
            "Teken een boot van een blad en bedenk waar Captain Frogu heen vaart.",
            "Vang vandaag vijf denkbeeldige vliegjes: wijs ze aan en klap ze dicht.",
            "Doe een vrolijke regendans van dertig seconden, ook als de zon schijnt.",
            "Vind vijf groene dingen in huis en fotografeer of benoem ze allemaal.",
            "Maak het mooiste plonsgeluid dat je kunt, drie pogingen, de beste telt.",
            "Kijk vanavond naar de lucht en tel hoeveel sterren je kunt vinden.",
            "Ren of loop een rondje door huis op kikkerpootjes, zo snel als veilig kan.",
            "Verstop een klein groen voorwerp en laat iemand anders het zoeken.",
            "Zing een liedje, maar vervang elk tweede woord door 'kwaak'.",
            "Loop duizend stappen extra vandaag, verdeeld over de hele dag mag ook.",
            "Spring van 'lelie' naar 'lelie': leg vijf kussens neer en spring eroverheen.",
            "Stuur iemand een lieve avondgroet met een kikker erbij, voor het slapengaan."
        };

        public MainPage()
        {
            this.InitializeComponent();

            _controllerTimer = new DispatcherTimer();
            _controllerTimer.Interval = TimeSpan.FromMilliseconds(50);
            _controllerTimer.Tick += ControllerTimer_Tick;

            _gameTimer = new DispatcherTimer();
            _gameTimer.Interval = TimeSpan.FromMilliseconds(30);
            _gameTimer.Tick += GameTimer_Tick;

            this.Loaded += MainPage_Loaded;
            this.Unloaded += MainPage_Unloaded;
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            LoadFavorites();
            LoadUserEntries();
            RenderUserEntries();
            LoadQuest();
            RenderDownloads();
            BuildLilyPads();
            UpdateGameRecords();

            if (!_eventsHooked)
            {
                Gamepad.GamepadAdded += Gamepad_GamepadAdded;
                Gamepad.GamepadRemoved += Gamepad_GamepadRemoved;
                _eventsHooked = true;
            }

            _controllerTimer.Start();
            _gameTimer.Start();

            // Eerste tegel krijgt focus, zodat de controller meteen werkt.
            NavHomeButton.Focus(FocusState.Programmatic);
        }

        private void MainPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _controllerTimer.Stop();
            _gameTimer.Stop();

            if (_eventsHooked)
            {
                Gamepad.GamepadAdded -= Gamepad_GamepadAdded;
                Gamepad.GamepadRemoved -= Gamepad_GamepadRemoved;
                _eventsHooked = false;
            }
        }

        // ---------- Navigatie tussen panelen ----------

        private void ShowPanel(UIElement panel)
        {
            HomePanel.Visibility = Visibility.Collapsed;
            LibraryPanel.Visibility = Visibility.Collapsed;
            AddPanel.Visibility = Visibility.Collapsed;
            DownloadsPanel.Visibility = Visibility.Collapsed;
            GamesPanel.Visibility = Visibility.Collapsed;
            FootballPanel.Visibility = Visibility.Collapsed;
            ControllerPanel.Visibility = Visibility.Collapsed;
            QuestPanel.Visibility = Visibility.Collapsed;
            HelpPanel.Visibility = Visibility.Collapsed;
            panel.Visibility = Visibility.Visible;
            EnsureVisibleFocus();
        }

        private void EnsureVisibleFocus()
        {
            var focused = FocusManager.GetFocusedElement() as Control;
            if (focused != null && focused.Visibility == Visibility.Visible &&
                IsDescendantVisible(focused))
            {
                return;
            }
            NavHomeButton.Focus(FocusState.Programmatic);
        }

        private static bool IsDescendantVisible(DependencyObject node)
        {
            while (node != null)
            {
                var element = node as UIElement;
                if (element != null && element.Visibility != Visibility.Visible)
                {
                    return false;
                }
                node = Windows.UI.Xaml.Media.VisualTreeHelper.GetParent(node);
            }
            return true;
        }

        private void NavHome_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(HomePanel);
        }

        private void NavDownloads_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(DownloadsPanel);
        }

        private void NavGames_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(GamesPanel);
            UpdateGameRecords();
        }

        private void NavFootball_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(FootballPanel);
            FootballPanel.Focus(FocusState.Programmatic);
        }

        private void NavLibrary_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(LibraryPanel);
        }

        private void NavController_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(ControllerPanel);
            UpdateController();
            ControllerPanel.Focus(FocusState.Programmatic);
        }

        private void NavQuest_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(QuestPanel);
            LoadQuest();
        }

        private void NavHelp_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(HelpPanel);
            HelpPanel.Focus(FocusState.Programmatic);
        }

        // ---------- Bibliotheek ----------

        private void LibraryItem1_Click(object sender, RoutedEventArgs e)
        {
            LibraryDetailText.Text =
                "Captain Frogu GBA-avontuur is nog in de maak. Zodra het als app of ROM klaar is, " +
                "installeer je het via Device Portal en start je het vanuit Dev Home. " +
                "Deze hub kan het niet zelf openen; dat blokkeert de Xbox-sandbox.";
        }

        private void LibraryItem2_Click(object sender, RoutedEventArgs e)
        {
            LibraryDetailText.Text =
                "Autovoetbal staat als eigen app op je Xbox. Start hem via Dev Home, Games and apps. " +
                "Dit park kan hem niet zelf openen; zie de Autovoetbal-attractie voor de route.";
        }

        private void LibraryItem3_Click(object sender, RoutedEventArgs e)
        {
            LibraryDetailText.Text =
                "Eigen GBA-homebrew speel je via een emulator-app die je in Dev Mode installeert. " +
                "Open die emulator in Dev Home en kies daar je ROM. " +
                "Deze hub kan geen ROMs scannen of starten; dat blokkeert de Xbox-sandbox.";
        }

        private static bool GetSettingBool(string key)
        {
            object value;
            if (ApplicationData.Current.LocalSettings.Values.TryGetValue(key, out value)
                && value is bool)
            {
                return (bool)value;
            }
            return false;
        }

        private static void SetSettingBool(string key, bool value)
        {
            ApplicationData.Current.LocalSettings.Values[key] = value;
        }

        private void LoadFavorites()
        {
            UpdateFavoriteButton(Fav1Button, GetSettingBool("fav-gba-avontuur"));
            UpdateFavoriteButton(Fav2Button, GetSettingBool("fav-autovoetbal"));
            UpdateFavoriteButton(Fav3Button, GetSettingBool("fav-gba-homebrew"));
            UpdateFavoriteButton(Fav4Button, GetSettingBool("fav-pokemon-eigen-gba"));
        }

        private static void UpdateFavoriteButton(Button button, bool isFavorite)
        {
            button.Content = isFavorite ? "Favoriet: aan" : "Favoriet: uit";
        }

        private void ToggleFavorite(string key, Button button)
        {
            bool next = !GetSettingBool(key);
            SetSettingBool(key, next);
            UpdateFavoriteButton(button, next);
        }

        private void Fav1_Click(object sender, RoutedEventArgs e)
        {
            ToggleFavorite("fav-gba-avontuur", Fav1Button);
        }

        private void Fav2_Click(object sender, RoutedEventArgs e)
        {
            ToggleFavorite("fav-autovoetbal", Fav2Button);
        }

        private void Fav3_Click(object sender, RoutedEventArgs e)
        {
            ToggleFavorite("fav-gba-homebrew", Fav3Button);
        }

        private void LibraryItem4_Click(object sender, RoutedEventArgs e)
        {
            // Alleen een tekstregel in het overzicht: geen ROM en geen
            // Pokémon-assets in dit project. De exacte versie kan Jasper
            // later zelf toevoegen via 'Homebrew toevoegen'.
            LibraryDetailText.Text =
                "Pokémon (eigen GBA-ROM) - GBA, eigen spel. Start via Dev Home, " +
                "dan de emulator, dan je ROM. Het ROM-bestand staat in de " +
                "emulator, niet in de hub; de hub bewaart alleen deze naam en je favoriet.";
        }

        private void Fav4_Click(object sender, RoutedEventArgs e)
        {
            ToggleFavorite("fav-pokemon-eigen-gba", Fav4Button);
        }


        // ---------- Eigen homebrew toevoegen ----------
        //
        // De hub bewaart alleen naam/type/notitie/favoriet in LocalSettings.
        // ROM-bestanden gaan in de emulator-app zelf; de hub kan door de
        // sandbox geen bestanden uploaden, scannen of starten.

        private void AddHomebrew_Click(object sender, RoutedEventArgs e)
        {
            AddMessageText.Text = "";
            ShowPanel(AddPanel);
            TitleTextBox.Focus(FocusState.Programmatic);
        }

        private void CancelAdd_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(LibraryPanel);
            AddHomebrewButton.Focus(FocusState.Programmatic);
        }

        private void EntryType_Click(object sender, RoutedEventArgs e)
        {
            _entryTypeIndex = (_entryTypeIndex + 1) % EntryTypes.Length;
            EntryTypeButton.Content = "Type: " + EntryTypes[_entryTypeIndex];
        }

        private void SaveEntry_Click(object sender, RoutedEventArgs e)
        {
            string title = (TitleTextBox.Text ?? "").Trim();
            if (title.Length == 0)
            {
                AddMessageText.Text = "Geef eerst een titel, dan kan ik het opslaan.";
                TitleTextBox.Focus(FocusState.Programmatic);
                return;
            }
            if (_userEntries.Count >= 50)
            {
                AddMessageText.Text = "Je bibliotheek zit vol (50 eigen items). Verwijder eerst iets ouds.";
                return;
            }

            var entry = new HomebrewEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                Title = title,
                Type = EntryTypes[_entryTypeIndex],
                Note = (NoteTextBox.Text ?? "").Trim()
            };
            _userEntries.Add(entry);
            SaveUserEntries();
            RenderUserEntries();

            TitleTextBox.Text = "";
            NoteTextBox.Text = "";
            AddMessageText.Text = "";

            ShowPanel(LibraryPanel);
            LibraryDetailText.Text = DetailTextForEntry(entry);
            AddHomebrewButton.Focus(FocusState.Programmatic);
        }

        private static string DetailTextForEntry(HomebrewEntry entry)
        {
            string note = entry.Note.Length > 0 ? " Notitie: " + entry.Note : "";
            if (entry.Type == "GBA-homebrew")
            {
                return "'" + entry.Title + "' staat in je hub-overzicht. Het ROM-bestand zelf " +
                       "bewaart de hub niet: zet dat in je emulator-app en start via " +
                       "Dev Home, dan de emulator, dan je ROM." + note;
            }
            if (entry.Type == "Emulator")
            {
                return "'" + entry.Title + "' open je in Dev Home. Kies in de emulator " +
                       "daarna je ROM. Deze hub kan de emulator niet zelf starten." + note;
            }
            return "'" + entry.Title + "' start je vanuit Dev Home. " +
                   "Deze hub is alleen je overzicht en kan andere apps niet openen." + note;
        }

        private void LoadUserEntries()
        {
            _userEntries.Clear();
            object value;
            if (!ApplicationData.Current.LocalSettings.Values.TryGetValue("user-entries-v1", out value))
            {
                return;
            }
            string raw = value as string;
            if (string.IsNullOrEmpty(raw))
            {
                return;
            }
            foreach (string line in raw.Split('\n'))
            {
                if (line.Length == 0)
                {
                    continue;
                }
                string[] parts = line.Split('|');
                if (parts.Length != 4)
                {
                    continue;
                }
                try
                {
                    _userEntries.Add(new HomebrewEntry
                    {
                        Id = Uri.UnescapeDataString(parts[0]),
                        Title = Uri.UnescapeDataString(parts[1]),
                        Type = Uri.UnescapeDataString(parts[2]),
                        Note = Uri.UnescapeDataString(parts[3])
                    });
                }
                catch (UriFormatException)
                {
                    // Kapotte regel overslaan, de rest blijft werken.
                }
            }
        }

        private void SaveUserEntries()
        {
            var lines = new List<string>();
            foreach (HomebrewEntry entry in _userEntries)
            {
                lines.Add(
                    Uri.EscapeDataString(entry.Id) + "|" +
                    Uri.EscapeDataString(entry.Title) + "|" +
                    Uri.EscapeDataString(entry.Type) + "|" +
                    Uri.EscapeDataString(entry.Note));
            }
            ApplicationData.Current.LocalSettings.Values["user-entries-v1"] =
                string.Join("\n", lines);
        }

        private static SolidColorBrush Brush(byte r, byte g, byte b)
        {
            return new SolidColorBrush(Color.FromArgb(255, r, g, b));
        }

        private void RenderUserEntries()
        {
            UserEntriesPanel.Children.Clear();

            if (_userEntries.Count == 0)
            {
                UserEntriesPanel.Children.Add(new TextBlock
                {
                    Text = "Nog geen eigen homebrew toegevoegd. Gebruik de knop 'Homebrew toevoegen' hierboven.",
                    FontSize = 22,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Brush(191, 232, 210)
                });
                return;
            }

            foreach (HomebrewEntry entry in _userEntries)
            {
                HomebrewEntry captured = entry;

                var row = new Grid();
                row.Margin = new Thickness(0, 0, 0, 14);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });

                var texts = new StackPanel();
                texts.Children.Add(new TextBlock
                {
                    Text = captured.Title,
                    FontSize = 28,
                    FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap
                });
                texts.Children.Add(new TextBlock
                {
                    Text = captured.Type + (captured.Note.Length > 0 ? " - " + captured.Note : ""),
                    FontSize = 20,
                    Margin = new Thickness(0, 4, 0, 0),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Brush(191, 232, 210)
                });

                var itemButton = new Button
                {
                    Content = texts,
                    Padding = new Thickness(22, 16, 22, 16),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Background = Brush(14, 74, 55),
                    Foreground = Brush(242, 255, 245)
                };
                itemButton.UseSystemFocusVisuals = true;
                itemButton.Click += (sender, args) =>
                {
                    LibraryDetailText.Text = DetailTextForEntry(captured);
                };
                Grid.SetColumn(itemButton, 0);
                row.Children.Add(itemButton);

                string favKey = "fav-user-" + captured.Id;
                var favButton = new Button
                {
                    Content = GetSettingBool(favKey) ? "Favoriet: aan" : "Favoriet: uit",
                    Margin = new Thickness(16, 0, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    FontSize = 22,
                    Background = Brush(18, 59, 44),
                    Foreground = Brush(242, 255, 245)
                };
                favButton.UseSystemFocusVisuals = true;
                favButton.Click += (sender, args) =>
                {
                    bool next = !GetSettingBool(favKey);
                    SetSettingBool(favKey, next);
                    favButton.Content = next ? "Favoriet: aan" : "Favoriet: uit";
                };
                Grid.SetColumn(favButton, 1);
                row.Children.Add(favButton);

                var deleteButton = new Button
                {
                    Content = "Verwijderen",
                    Margin = new Thickness(16, 0, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    FontSize = 22,
                    Background = Brush(90, 35, 35),
                    Foreground = Brush(242, 255, 245)
                };
                deleteButton.UseSystemFocusVisuals = true;
                deleteButton.Click += (sender, args) =>
                {
                    _userEntries.Remove(captured);
                    ApplicationData.Current.LocalSettings.Values.Remove(favKey);
                    SaveUserEntries();
                    RenderUserEntries();
                    LibraryDetailText.Text =
                        "'" + captured.Title + "' is uit je hub-bibliotheek verwijderd. " +
                        "Een bestand in je emulator blijft gewoon staan; de hub bewaarde alleen de naam.";
                };
                Grid.SetColumn(deleteButton, 2);
                row.Children.Add(deleteButton);

                UserEntriesPanel.Children.Add(row);
            }
        }

        // ---------- Controller tester ----------

        private async void Gamepad_GamepadAdded(object sender, Gamepad e)
        {
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (ControllerPanel.Visibility == Visibility.Visible)
                {
                    ControllerStatusText.Text = "Controller verbonden. Druk op knoppen om te testen.";
                }
            });
        }

        private async void Gamepad_GamepadRemoved(object sender, Gamepad e)
        {
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                ControllerStatusText.Text =
                    "Controller weggevallen. Verbind hem opnieuw; de tester gaat dan vanzelf verder.";
                ControllerButtonsText.Text = "Knoppen: -";
                ControllerSticksText.Text = "Sticks: -";
                ControllerTriggersText.Text = "Triggers: -";
                LeftStickTransform.X = 0;
                LeftStickTransform.Y = 0;
                RightStickTransform.X = 0;
                RightStickTransform.Y = 0;
            });
        }

        private void ControllerTimer_Tick(object sender, object e)
        {
            if (ControllerPanel.Visibility == Visibility.Visible)
            {
                UpdateController();
            }
        }

        private static double ApplyDeadzone(double value)
        {
            const double deadzone = 0.15;
            if (Math.Abs(value) < deadzone)
            {
                return 0.0;
            }
            return value;
        }

        private static string FormatValue(double value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private void UpdateController()
        {
            if (Gamepad.Gamepads.Count == 0)
            {
                ControllerStatusText.Text =
                    "Geen controller gevonden. Druk op de Xbox-knop op je controller om hem te verbinden.";
                ControllerButtonsText.Text = "Knoppen: -";
                ControllerSticksText.Text = "Sticks: -";
                ControllerTriggersText.Text = "Triggers: -";
                LeftStickTransform.X = 0;
                LeftStickTransform.Y = 0;
                RightStickTransform.X = 0;
                RightStickTransform.Y = 0;
                return;
            }

            GamepadReading reading = Gamepad.Gamepads[0].GetCurrentReading();

            ControllerStatusText.Text = "Controller verbonden. Druk op knoppen om te testen.";

            var pressed = new List<string>();
            if ((reading.Buttons & GamepadButtons.A) == GamepadButtons.A) pressed.Add("A");
            if ((reading.Buttons & GamepadButtons.B) == GamepadButtons.B) pressed.Add("B");
            if ((reading.Buttons & GamepadButtons.X) == GamepadButtons.X) pressed.Add("X");
            if ((reading.Buttons & GamepadButtons.Y) == GamepadButtons.Y) pressed.Add("Y");
            if ((reading.Buttons & GamepadButtons.LeftShoulder) == GamepadButtons.LeftShoulder) pressed.Add("LB");
            if ((reading.Buttons & GamepadButtons.RightShoulder) == GamepadButtons.RightShoulder) pressed.Add("RB");
            if ((reading.Buttons & GamepadButtons.LeftThumbstick) == GamepadButtons.LeftThumbstick) pressed.Add("LS-klik");
            if ((reading.Buttons & GamepadButtons.RightThumbstick) == GamepadButtons.RightThumbstick) pressed.Add("RS-klik");
            if ((reading.Buttons & GamepadButtons.DPadUp) == GamepadButtons.DPadUp) pressed.Add("D-pad omhoog");
            if ((reading.Buttons & GamepadButtons.DPadDown) == GamepadButtons.DPadDown) pressed.Add("D-pad omlaag");
            if ((reading.Buttons & GamepadButtons.DPadLeft) == GamepadButtons.DPadLeft) pressed.Add("D-pad links");
            if ((reading.Buttons & GamepadButtons.DPadRight) == GamepadButtons.DPadRight) pressed.Add("D-pad rechts");
            if ((reading.Buttons & GamepadButtons.Menu) == GamepadButtons.Menu) pressed.Add("Menu");
            if ((reading.Buttons & GamepadButtons.View) == GamepadButtons.View) pressed.Add("View");

            ControllerButtonsText.Text = pressed.Count == 0
                ? "Knoppen: geen ingedrukt"
                : "Knoppen: " + string.Join(", ", pressed);

            double leftX = ApplyDeadzone(reading.LeftThumbstickX);
            double leftY = ApplyDeadzone(reading.LeftThumbstickY);
            double rightX = ApplyDeadzone(reading.RightThumbstickX);
            double rightY = ApplyDeadzone(reading.RightThumbstickY);

            ControllerSticksText.Text =
                "Linkerstick: " + FormatValue(leftX) + ", " + FormatValue(leftY) +
                "    Rechterstick: " + FormatValue(rightX) + ", " + FormatValue(rightY);

            ControllerTriggersText.Text =
                "LT: " + FormatValue(reading.LeftTrigger) +
                "    RT: " + FormatValue(reading.RightTrigger);

            // Stippen in de vakjes: 46 pixels uitslag bij volle stick.
            LeftStickTransform.X = leftX * 46.0;
            LeftStickTransform.Y = -leftY * 46.0;
            RightStickTransform.X = rightX * 46.0;
            RightStickTransform.Y = -rightY * 46.0;
        }

        // ---------- Daily quest ----------

        private static string TodayKey()
        {
            return DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }

        private void LoadQuest()
        {
            DateTime today = DateTime.Now.Date;
            string key = TodayKey();
            int seed = int.Parse(key, CultureInfo.InvariantCulture);

            // Deterministisch: dezelfde datum geeft altijd dezelfde quest.
            int mixed = (int)((seed * 1103515245L + 12345L) & 0x7fffffffL);
            int index = mixed % QuestTitles.Length;

            QuestDateText.Text = "Datum: " + today.ToString("dddd d MMMM yyyy", new CultureInfo("nl-NL"));
            QuestTitleText.Text = QuestTitles[index];
            QuestDescriptionText.Text = QuestDescriptions[index];
            QuestSeedText.Text = "Seed: FROGU-" + key;

            bool done = GetSettingBool("quest-done-" + key);
            QuestStatusText.Text = done ? "Gedaan! Goed bezig, kikkerheld." : "";
            QuestDoneButton.Content = done ? "Toch niet gedaan" : "Quest gedaan!";
            int stamps = GetSettingInt("quest-stamps-count");
            QuestStampsText.Text = stamps == 0
                ? "Stamps: nog geen. Doe de quest en verdien je eerste stamp."
                : "Stamps: " + stamps + "  " + new string('*', Math.Min(stamps, 30));
        }

        private void QuestDone_Click(object sender, RoutedEventArgs e)
        {
            string today = TodayKey();
            string key = "quest-done-" + today;
            bool next = !GetSettingBool(key);
            SetSettingBool(key, next);
            if (next)
            {
                // Een stamp per dag, ook als je de quest aan/uit zet.
                object last;
                string lastStamp = ApplicationData.Current.LocalSettings.Values.TryGetValue("quest-stamp-last", out last)
                    ? last as string : null;
                if (lastStamp != today)
                {
                    SetSettingInt("quest-stamps-count", GetSettingInt("quest-stamps-count") + 1);
                    ApplicationData.Current.LocalSettings.Values["quest-stamp-last"] = today;
                }
            }
            LoadQuest();
        }

        private static int GetSettingInt(string key)
        {
            object value;
            if (ApplicationData.Current.LocalSettings.Values.TryGetValue(key, out value)
                && value is int)
            {
                return (int)value;
            }
            return 0;
        }

        private static void SetSettingInt(string key, int value)
        {
            ApplicationData.Current.LocalSettings.Values[key] = value;
        }
        // ---------- Download-bibliotheek ----------
        //
        // Catalogus van legitieme Dev Mode homebrew/emulators/tools.
        // Het park downloadt of installeert zelf niks: Jasper downloadt
        // op zijn iPhone vanaf de officiele bron en installeert via
        // Device Portal. Geen ROMs/BIOS in de catalogus.

        private sealed class DownloadItem
        {
            public string Name;
            public string Category;
            public string Description;
            public string Source;
            public string Hint;
        }

        private static readonly DownloadItem[] DownloadCatalog =
        {
            // CATALOGUS-START
            new DownloadItem
            {
                Name = "RetroArch (ANGLE-build)",
                Category = "Emulator - aanrader",
                Description = "Veel oude consoles in een app: NES, SNES, Game Boy, GBA, Genesis en PS1 passen goed bij Xbox One. Eigen games zet je er zelf in; die zitten er niet bij. Licentie GPLv3.",
                Source = "github.com/XboxEmulationHub/RetroArch - Releases",
                Hint = "Kies de ANGLE-build voor Xbox One (niet Mesa, dat is voor Series). Hoofdpackage plus Microsoft.VCLibs.x64.14.00.appx, type Game. Update de N64/Saturn-cores niet via Core Downloader, dat breekt ze."
            },
            new DownloadItem
            {
                Name = "PPSSPP",
                Category = "Emulator PSP - aanrader",
                Description = "PSP-emulator van het project zelf, licht genoeg voor de meeste PSP-games op Xbox One. Geen BIOS nodig, wel je eigen games. Licentie GPL-2.0-or-later.",
                Source = "dev.ppsspp.org/docs/getting-started/how-to-run-on-xbox",
                Hint = "Download de officiele UWP-build, pak de zip uit en installeer de .msix via Device Portal. Type Game."
            },
            new DownloadItem
            {
                Name = "Flycast",
                Category = "Emulator Dreamcast",
                Description = "Dreamcast, Naomi en Atomiswave. Prestaties wisselen per game op Xbox One. Licentie GPLv2.",
                Source = "flyinghead.github.io/flycast-builds",
                Hint = "Haal de Xbox-build van de builds-pagina, installeer de .appx via Device Portal, type Game. Sommige games vragen een eigen Dreamcast-BIOS-dump."
            },
            new DownloadItem
            {
                Name = "DevilutionX",
                Category = "Game - Diablo 1",
                Description = "Source port van Diablo 1 en Hellfire met officiele Xbox One-build. Licentie: Sustainable Use License (niet-commercieel).",
                Source = "github.com/diasurgical/devilutionX - Releases",
                Hint = "Download devilutionx-xbox-one.zip, pak uit, installeer .appx plus VCLibs-dependency, type Game. Eigen DIABDAT.MPQ van je cd of GOG nodig; game-data zit er niet bij."
            },
            new DownloadItem
            {
                Name = "XBSX2 (SSE4)",
                Category = "Emulator PS2 - experimenteel",
                Description = "PS2-emulator (PCSX2-fork). Op Xbox One alleen lichte games kansrijk, zware 3D zal haperingen geven. Licentie GPLv3.",
                Source = "github.com/XboxEmulationHub/XBSX2 - Releases",
                Hint = "Alleen de SSE4-build voor Xbox One, de AVX2-build crasht op de One. .msixbundle via Device Portal, type Game. Eigen PS2-BIOS-dump verplicht, wordt niet meegeleverd."
            },
            new DownloadItem
            {
                Name = "DolphinUWP",
                Category = "Emulator GameCube/Wii - experimenteel",
                Description = "GameCube en Wii, maar het project waarschuwt zelf: verwacht op Xbox One dat games niet goed draaien. Niet van het Dolphin-team. Licentie GPLv2-or-later.",
                Source = "github.com/danprice142/dolphin-uwp - Releases",
                Hint = "DolphinWinRT x64 .msix via Device Portal, type Game. Alleen als experiment."
            },
            new DownloadItem
            {
                Name = "RetriX",
                Category = "Emulator - oud alternatief",
                Description = "Lichte libretro-frontend met gamepad-menu, gebouwd voor UWP en Xbox One. Eenvoudiger dan RetroArch, maar oud en inactief. Licentie BSD-3-Clause.",
                Source = "github.com/aftnet/retrix - Releases",
                Hint = ".appxbundle x64 via Device Portal. Dependencies en beste type niet zeker, eerst zelf testen."
            },
            new DownloadItem
            {
                Name = "LaunchPass",
                Category = "Frontend - heeft pc nodig",
                Description = "Mooie launcher voor je geinstalleerde emulators, alleen met gamepad. Setup vraagt LaunchBox op een pc en een voorbereide USB-bibliotheek, dus zonder pc beperkt bruikbaar. Licentie GPL-2.0.",
                Source = "github.com/Misunderstood-Wookiee/LaunchPass - Releases",
                Hint = ".appxbundle plus 3 dependency-.appx bestanden. Type moet App blijven, niet Game. Project is gearchiveerd, geen updates meer."
            },
            new DownloadItem
            {
                Name = "Moonlight Xbox",
                Category = "Streaming - heeft pc nodig",
                Description = "Stream games van een pc met Sunshine of GeForce naar je Xbox. Zonder pc heb je hier niks aan, voor later bewaard. Licentie GPL-3.0.",
                Source = "github.com/TheElixZammuto/moonlight-xbox - Releases",
                Hint = ".msixbundle plus Microsoft.UI.Xaml.2.7.appx en VCLibs, type App. Buiten Dev Mode bestaat ook een Store-versie."
            },
            new DownloadItem
            {
                Name = "Xenia Canary UWP",
                Category = "Emulator Xbox 360 - experimenteel",
                Description = "Xbox 360-emulator, maar op Xbox One zware prestatieproblemen; vooral een Series-verhaal. Alleen als experiment. Licentie BSD-3-Clause.",
                Source = "github.com/SirMangler/xenia - Releases",
                Hint = "Type Game verplicht, anders crasht hij bij start. Alleen XEX/GOD-formaat van eigen games, geen ISO."
            },
            // CATALOGUS-EINDE
        };

        private void RenderDownloads()
        {
            DownloadsList.Children.Clear();
            foreach (DownloadItem item in DownloadCatalog)
            {
                var stack = new StackPanel();
                stack.Children.Add(new TextBlock
                {
                    Text = item.Name + "  -  " + item.Category,
                    FontSize = 28,
                    FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Brush(242, 255, 245)
                });
                stack.Children.Add(new TextBlock
                {
                    Text = item.Description,
                    FontSize = 22,
                    Margin = new Thickness(0, 8, 0, 0),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Brush(191, 232, 210)
                });
                stack.Children.Add(new TextBlock
                {
                    Text = "Bron: " + item.Source,
                    FontSize = 22,
                    Margin = new Thickness(0, 8, 0, 0),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Brush(123, 216, 143)
                });
                stack.Children.Add(new TextBlock
                {
                    Text = "Installatie: " + item.Hint,
                    FontSize = 22,
                    Margin = new Thickness(0, 6, 0, 0),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Brush(191, 232, 210)
                });
                // Focusbare kaart: zonder muismodus kan de D-pad alleen
                // scrollen als elk item zelf focus kan krijgen.
                var card = new Button
                {
                    Margin = new Thickness(0, 0, 0, 16),
                    Padding = new Thickness(22),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Background = Brush(14, 74, 55),
                    Foreground = Brush(242, 255, 245),
                    Content = stack
                };
                DownloadsList.Children.Add(card);
            }
        }

        // ---------- Minigames ----------

        private void UpdateGameRecords()
        {
            int reactionBest = GetSettingInt("game-reaction-best-ms");
            ReactionBestText.Text = reactionBest == 0
                ? "Record: nog geen"
                : "Record: " + reactionBest + " ms";
            int lilyBest = GetSettingInt("game-lily-best");
            LilyScoreText.Text = "Score: " + _lilyScore + "   Record: "
                + (lilyBest == 0 ? "nog geen" : lilyBest.ToString(CultureInfo.InvariantCulture));
            int memoryBest = GetSettingInt("game-memory-best");
            MemoryBestText.Text = memoryBest == 0
                ? "Record: nog geen"
                : "Record: ronde " + memoryBest;
        }

        private void GameTimer_Tick(object sender, object e)
        {
            if (_reactionState == 1 && DateTime.Now >= _reactionReadyAt)
            {
                _reactionState = 2;
                _reactionShownAt = DateTime.Now;
                ReactionStatusText.Text = "KWA AK NU! Druk op de knop!";
                ReactionButton.Content = "KWA AK!";
            }

            if (_lilyRunning && DateTime.Now >= _lilyNextMove)
            {
                _lilyHighlight = (_lilyHighlight + 1) % _lilyPads.Count;
                PaintLilyPads();
                int interval = Math.Max(180, 520 - _lilyScore * 35);
                _lilyNextMove = DateTime.Now.AddMilliseconds(interval);
            }
        }

        private void ReactionButton_Click(object sender, RoutedEventArgs e)
        {
            if (_reactionState == 0)
            {
                _reactionState = 1;
                _reactionReadyAt = DateTime.Now.AddMilliseconds(_random.Next(1200, 3500));
                ReactionStatusText.Text = "Wachten... nog niet drukken...";
                ReactionButton.Content = "Wachten...";
                return;
            }
            if (_reactionState == 1)
            {
                _reactionState = 0;
                ReactionStatusText.Text = "Te vroeg! De kikker schrok. Druk op Start en wacht op KWA AK NU.";
                ReactionButton.Content = "Start reactiespel";
                return;
            }
            int ms = (int)(DateTime.Now - _reactionShownAt).TotalMilliseconds;
            _reactionState = 0;
            ReactionButton.Content = "Start reactiespel";
            int best = GetSettingInt("game-reaction-best-ms");
            if (best == 0 || ms < best)
            {
                SetSettingInt("game-reaction-best-ms", ms);
                ReactionStatusText.Text = "KWA AK! " + ms + " ms - nieuw record!";
            }
            else
            {
                ReactionStatusText.Text = "KWA AK! " + ms + " ms. Record blijft " + best + " ms.";
            }
            UpdateGameRecords();
        }

        private void BuildLilyPads()
        {
            if (_lilyPads.Count > 0)
            {
                return;
            }
            for (int i = 0; i < 5; i++)
            {
                var pad = new Ellipse
                {
                    Width = 120,
                    Height = 70,
                    Fill = Brush(30, 122, 70)
                };
                Canvas.SetLeft(pad, 30 + i * 150);
                Canvas.SetTop(pad, 50);
                LilyCanvas.Children.Add(pad);
                _lilyPads.Add(pad);
            }
            _lilyGolden = _random.Next(5);
            PaintLilyPads();
        }

        private void PaintLilyPads()
        {
            for (int i = 0; i < _lilyPads.Count; i++)
            {
                if (i == _lilyHighlight && i == _lilyGolden)
                {
                    _lilyPads[i].Fill = Brush(244, 197, 66);
                }
                else if (i == _lilyHighlight)
                {
                    _lilyPads[i].Fill = Brush(123, 216, 143);
                }
                else if (i == _lilyGolden)
                {
                    _lilyPads[i].Fill = Brush(184, 134, 11);
                }
                else
                {
                    _lilyPads[i].Fill = Brush(30, 122, 70);
                }
            }
        }

        private void LilyStart_Click(object sender, RoutedEventArgs e)
        {
            _lilyScore = 0;
            _lilyLives = 3;
            _lilyGolden = _random.Next(5);
            _lilyHighlight = 0;
            _lilyRunning = true;
            _lilyNextMove = DateTime.Now.AddMilliseconds(520);
            PaintLilyPads();
            LilyStatusText.Text = "Spring als het licht op het gouden blad staat. Je hebt 3 levens.";
            UpdateGameRecords();
            LilyJumpButton.Focus(FocusState.Programmatic);
        }

        private void LilyJump_Click(object sender, RoutedEventArgs e)
        {
            if (!_lilyRunning)
            {
                LilyStatusText.Text = "Druk eerst op Start springen.";
                return;
            }
            if (_lilyHighlight == _lilyGolden)
            {
                _lilyScore++;
                _lilyGolden = _random.Next(5);
                LilyStatusText.Text = "Plons! Raak. Score " + _lilyScore + ", levens " + _lilyLives + ". Het licht gaat sneller.";
            }
            else
            {
                _lilyLives--;
                if (_lilyLives <= 0)
                {
                    _lilyRunning = false;
                    int best = GetSettingInt("game-lily-best");
                    if (_lilyScore > best)
                    {
                        SetSettingInt("game-lily-best", _lilyScore);
                    }
                    LilyStatusText.Text = "Game over. Score " + _lilyScore + ". Druk op Start springen voor nog een ronde.";
                }
                else
                {
                    LilyStatusText.Text = "Mis! Nog " + _lilyLives + " levens. Wacht tot het licht op goud staat.";
                }
            }
            PaintLilyPads();
            UpdateGameRecords();
        }

        private Button[] MemoryButtons()
        {
            return new[] { MemBtn0, MemBtn1, MemBtn2, MemBtn3 };
        }

        private async void MemoryStart_Click(object sender, RoutedEventArgs e)
        {
            if (_memoryShowing)
            {
                return;
            }
            _memorySequence.Clear();
            _memorySequence.Add(_random.Next(4));
            await ShowMemorySequence();
        }

        private async System.Threading.Tasks.Task ShowMemorySequence()
        {
            _memoryShowing = true;
            _memoryAccepting = false;
            MemoryStatusText.Text = "Kijk goed: ronde " + _memorySequence.Count + "...";
            await System.Threading.Tasks.Task.Delay(600);
            Button[] buttons = MemoryButtons();
            string[] names = { "Groen", "Geel", "Blauw", "Roze" };
            foreach (int step in _memorySequence)
            {
                MemoryStatusText.Text = names[step] + "!";
                buttons[step].Opacity = 0.35;
                await System.Threading.Tasks.Task.Delay(550);
                buttons[step].Opacity = 1.0;
                await System.Threading.Tasks.Task.Delay(250);
            }
            _memoryInputIndex = 0;
            _memoryShowing = false;
            _memoryAccepting = true;
            MemoryStatusText.Text = "Jouw beurt: herhaal " + _memorySequence.Count + " bladen.";
        }

        private async void MemoryPress(int index)
        {
            if (!_memoryAccepting || _memoryShowing)
            {
                return;
            }
            if (_memorySequence[_memoryInputIndex] != index)
            {
                _memoryAccepting = false;
                int reached = _memorySequence.Count;
                int best = GetSettingInt("game-memory-best");
                if (reached > best)
                {
                    SetSettingInt("game-memory-best", reached);
                }
                MemoryStatusText.Text = "Fout blad! Je haalde ronde " + reached
                    + ". Druk op Start geheugenspel voor opnieuw.";
                UpdateGameRecords();
                return;
            }
            _memoryInputIndex++;
            if (_memoryInputIndex >= _memorySequence.Count)
            {
                _memoryAccepting = false;
                MemoryStatusText.Text = "Goed! Volgende ronde...";
                _memorySequence.Add(_random.Next(4));
                await System.Threading.Tasks.Task.Delay(700);
                await ShowMemorySequence();
            }
            else
            {
                MemoryStatusText.Text = "Goed, nog "
                    + (_memorySequence.Count - _memoryInputIndex) + " te gaan.";
            }
        }

        private void MemBtn0_Click(object sender, RoutedEventArgs e) { MemoryPress(0); }
        private void MemBtn1_Click(object sender, RoutedEventArgs e) { MemoryPress(1); }
        private void MemBtn2_Click(object sender, RoutedEventArgs e) { MemoryPress(2); }
        private void MemBtn3_Click(object sender, RoutedEventArgs e) { MemoryPress(3); }

    }
}
