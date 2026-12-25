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
        private bool _eventsHooked;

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

            this.Loaded += MainPage_Loaded;
            this.Unloaded += MainPage_Unloaded;
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            LoadFavorites();
            LoadUserEntries();
            RenderUserEntries();
            LoadQuest();

            if (!_eventsHooked)
            {
                Gamepad.GamepadAdded += Gamepad_GamepadAdded;
                Gamepad.GamepadRemoved += Gamepad_GamepadRemoved;
                _eventsHooked = true;
            }

            _controllerTimer.Start();

            // Eerste tegel krijgt focus, zodat de controller meteen werkt.
            NavLibraryButton.Focus(FocusState.Programmatic);
        }

        private void MainPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _controllerTimer.Stop();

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
            ControllerPanel.Visibility = Visibility.Collapsed;
            QuestPanel.Visibility = Visibility.Collapsed;
            HelpPanel.Visibility = Visibility.Collapsed;
            panel.Visibility = Visibility.Visible;
        }

        private void NavLibrary_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(LibraryPanel);
        }

        private void NavController_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(ControllerPanel);
            UpdateController();
        }

        private void NavQuest_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(QuestPanel);
            LoadQuest();
        }

        private void NavHelp_Click(object sender, RoutedEventArgs e)
        {
            ShowPanel(HelpPanel);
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
                "Modbaar autovoetbal is nog in de maak: eigen arena's, zwaartekracht en regels. " +
                "Installeren gaat straks via Device Portal, starten via Dev Home.";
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
        }

        private void QuestDone_Click(object sender, RoutedEventArgs e)
        {
            string key = "quest-done-" + TodayKey();
            SetSettingBool(key, !GetSettingBool(key));
            LoadQuest();
        }
    }
}
