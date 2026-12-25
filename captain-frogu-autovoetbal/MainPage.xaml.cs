using System;
using System.Diagnostics;
using System.Globalization;
using Windows.Gaming.Input;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;

namespace CaptainFroguAutovoetbal
{
    /// <summary>
    /// Captain Frogu Autovoetbal: eigen 2D autovoetbal voor Xbox One
    /// Dev Mode. XAML Canvas + shapes, DispatcherTimer als game-loop,
    /// controller via Windows.Gaming.Input polling.
    ///
    /// Arena (logisch 1600x900): jouw goal links (groen), AI-goal rechts
    /// (roze). Jij start links en scoort dus rechts, de AI scoort links.
    /// </summary>
    public sealed partial class MainPage : Page
    {
        private enum GameState
        {
            Menu,
            Countdown,
            Playing,
            Paused,
            GoalMessage,
            Ended
        }

        private sealed class Car
        {
            public double X;
            public double Y;
            public double VX;
            public double VY;
            public double Boost = 50;
            public int Facing = 1;
            public bool OnGround = true;
            public bool Boosting;
            public double KickCooldown;
        }

        // Arena-maten (logische pixels)
        private const double ArenaWidth = 1600;
        private const double FloorY = 820;
        private const double CeilingY = 24;
        private const double CarWidth = 110;
        private const double CarHeight = 64;
        private const double CarMinX = 86;
        private const double CarMaxX = ArenaWidth - 86 - CarWidth;
        private const double GoalTopY = 612;

        // Mods
        private static readonly string[] GravityLabels = { "Laag", "Normaal", "Hoog" };
        private static readonly double[] GravityValues = { 1100, 1600, 2200 };
        private static readonly string[] BallSizeLabels = { "Klein", "Normaal", "Groot" };
        private static readonly double[] BallRadiusValues = { 26, 36, 48 };
        private static readonly string[] CarSpeedLabels = { "Normaal", "Snel" };
        private static readonly double[] CarSpeedValues = { 520, 650 };
        private static readonly string[] AiLabels = { "Makkelijk", "Normaal", "Moeilijk" };
        private static readonly double[] AiMaxSpeedValues = { 380, 470, 560 };
        private static readonly double[] AiReactionValues = { 0.35, 0.22, 0.12 };
        private static readonly double[] AiJumpChanceValues = { 0.35, 0.6, 0.85 };
        private static readonly string[] MatchLengthLabels = { "1 minuut", "2 minuten", "3 minuten" };
        private static readonly double[] MatchLengthValues = { 60, 120, 180 };

        private int _gravityIndex = 1;
        private int _ballSizeIndex = 1;
        private int _carSpeedIndex;
        private int _aiIndex = 1;
        private int _matchLengthIndex = 1;

        private double _gravity = 1600;
        private double _ballRadius = 36;

        // Daily seed: boost-pad posities en arena-accentkleur
        private static readonly double[][] PadLayouts =
        {
            new double[] { 280, 640, 960, 1320 },
            new double[] { 420, 740, 1060, 1400 },
            new double[] { 240, 560, 1040, 1360 },
            new double[] { 500, 800, 1100, 1440 }
        };
        private static readonly string[] AccentNames =
            { "Leliegroen", "Zonlicht", "Bessenroze", "Hemelblauw" };
        private static readonly Color[] AccentColors =
        {
            Color.FromArgb(255, 123, 216, 143),
            Color.FromArgb(255, 244, 197, 66),
            Color.FromArgb(255, 244, 114, 182),
            Color.FromArgb(255, 125, 211, 252)
        };

        private readonly DispatcherTimer _timer;
        private readonly Stopwatch _stopwatch = new Stopwatch();
        private readonly Random _random = new Random();
        private readonly Car _player = new Car();
        private readonly Car _ai = new Car();
        private Ellipse[] _padEllipses;
        private readonly double[] _padX = new double[4];
        private readonly bool[] _padActive = { true, true, true, true };
        private readonly double[] _padTimer = new double[4];

        private GameState _state = GameState.Menu;
        private GameState _stateBeforePause = GameState.Playing;
        private bool _eventsHooked;

        private double _ballX = 800;
        private double _ballY = 784;
        private double _ballVX;
        private double _ballVY;

        private int _playerScore;
        private int _aiScore;
        private double _timeLeft = 120;
        private bool _goldenGoal;
        private bool _pendingEnd;
        private double _countdownTimer;
        private double _goalMessageTimer;
        private double _messageTimer;

        // Invoer
        private GamepadButtons _padButtons;
        private GamepadButtons _prevPadButtons;
        private double _padStickX;
        private bool _keyLeft;
        private bool _keyRight;
        private bool _keyBoost;
        private bool _jumpQueued;

        // AI-beslissingen
        private double _aiTargetX = 1175;
        private double _aiDecisionTimer;
        private double _aiJumpCooldown;
        private bool _aiWantJump;
        private bool _aiWantBoost;

        public MainPage()
        {
            this.InitializeComponent();

            _padEllipses = new[] { Pad0Ellipse, Pad1Ellipse, Pad2Ellipse, Pad3Ellipse };

            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(16);
            _timer.Tick += Timer_Tick;

            this.Loaded += MainPage_Loaded;
            this.Unloaded += MainPage_Unloaded;

            ApplyDailySeed();
            ApplyMods();
            UpdateModButtons();
            ResetPositions();
            Render();
            UpdateHud();
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            if (!_eventsHooked)
            {
                Gamepad.GamepadAdded += Gamepad_GamepadAdded;
                Gamepad.GamepadRemoved += Gamepad_GamepadRemoved;
                _eventsHooked = true;
            }
            _stopwatch.Restart();
            _timer.Start();
            StartButton.Focus(FocusState.Programmatic);
        }

        private void MainPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _timer.Stop();
            if (_eventsHooked)
            {
                Gamepad.GamepadAdded -= Gamepad_GamepadAdded;
                Gamepad.GamepadRemoved -= Gamepad_GamepadRemoved;
                _eventsHooked = false;
            }
        }

        private async void Gamepad_GamepadAdded(object sender, Gamepad e)
        {
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (_state == GameState.Paused)
                {
                    PauseInfoText.Text = "Controller weer verbonden. Hervat als je klaar bent.";
                }
            });
        }

        private async void Gamepad_GamepadRemoved(object sender, Gamepad e)
        {
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (_state == GameState.Playing || _state == GameState.Countdown)
                {
                    PauseGame(true);
                }
                else if (_state == GameState.Paused)
                {
                    PauseInfoText.Text = "Controller weggevallen. Verbind hem opnieuw en hervat daarna.";
                }
            });
        }

        // ---------- Daily seed en mods ----------

        private void ApplyDailySeed()
        {
            string key = DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            int seed = int.Parse(key, CultureInfo.InvariantCulture);
            int mixed = (int)((seed * 1103515245L + 12345L) & 0x7fffffffL);
            int variant = mixed % PadLayouts.Length;

            for (int i = 0; i < _padX.Length; i++)
            {
                _padX[i] = PadLayouts[variant][i];
                Canvas.SetLeft(_padEllipses[i], _padX[i] - 32);
                Canvas.SetTop(_padEllipses[i], FloorY - 18);
                _padEllipses[i].Fill = new SolidColorBrush(AccentColors[variant]);
                _padActive[i] = true;
                _padEllipses[i].Opacity = 1.0;
            }
            AccentCircle.Stroke = new SolidColorBrush(AccentColors[variant]);

            SeedText.Text = "Daily seed: FROGU-" + key +
                "  -  Arena: " + AccentNames[variant] +
                "  -  Boost-pads variant " + "ABCD"[variant] +
                " (zelfde datum = zelfde variant voor Jasper, Dee en Jimmy)";
        }

        private void ApplyMods()
        {
            _gravity = GravityValues[_gravityIndex];
            _ballRadius = BallRadiusValues[_ballSizeIndex];
            BallEllipse.Width = _ballRadius * 2;
            BallEllipse.Height = _ballRadius * 2;
        }

        private void UpdateModButtons()
        {
            GravityButton.Content = "Zwaartekracht: " + GravityLabels[_gravityIndex];
            BallSizeButton.Content = "Balgrootte: " + BallSizeLabels[_ballSizeIndex];
            CarSpeedButton.Content = "Autosnelheid: " + CarSpeedLabels[_carSpeedIndex];
            AiLevelButton.Content = "AI: " + AiLabels[_aiIndex];
            MatchLengthButton.Content = "Wedstrijdlengte: " + MatchLengthLabels[_matchLengthIndex];
            if (_state == GameState.Menu)
            {
                _timeLeft = MatchLengthValues[_matchLengthIndex];
                UpdateHud();
            }
        }

        private void Gravity_Click(object sender, RoutedEventArgs e)
        {
            _gravityIndex = (_gravityIndex + 1) % GravityLabels.Length;
            ApplyMods();
            UpdateModButtons();
            ResetPositions();
            Render();
        }

        private void BallSize_Click(object sender, RoutedEventArgs e)
        {
            _ballSizeIndex = (_ballSizeIndex + 1) % BallSizeLabels.Length;
            ApplyMods();
            UpdateModButtons();
            ResetPositions();
            Render();
        }

        private void CarSpeed_Click(object sender, RoutedEventArgs e)
        {
            _carSpeedIndex = (_carSpeedIndex + 1) % CarSpeedLabels.Length;
            UpdateModButtons();
        }

        private void AiLevel_Click(object sender, RoutedEventArgs e)
        {
            _aiIndex = (_aiIndex + 1) % AiLabels.Length;
            UpdateModButtons();
        }

        private void MatchLength_Click(object sender, RoutedEventArgs e)
        {
            _matchLengthIndex = (_matchLengthIndex + 1) % MatchLengthLabels.Length;
            UpdateModButtons();
        }

        // ---------- Wedstrijdverloop ----------

        private void Start_Click(object sender, RoutedEventArgs e)
        {
            StartMatch();
        }

        private void PlayAgain_Click(object sender, RoutedEventArgs e)
        {
            StartMatch();
        }

        private void Restart_Click(object sender, RoutedEventArgs e)
        {
            StartMatch();
        }

        private void StartMatch()
        {
            ApplyMods();
            _playerScore = 0;
            _aiScore = 0;
            _goldenGoal = false;
            _pendingEnd = false;
            _timeLeft = MatchLengthValues[_matchLengthIndex];
            _player.Boost = 50;
            _ai.Boost = 50;
            for (int i = 0; i < _padActive.Length; i++)
            {
                _padActive[i] = true;
                _padTimer[i] = 0;
                _padEllipses[i].Opacity = 1.0;
            }
            MenuPanel.Visibility = Visibility.Collapsed;
            PausePanel.Visibility = Visibility.Collapsed;
            EndPanel.Visibility = Visibility.Collapsed;
            ClearKeys();
            ResetPositions();
            StartCountdown();
            RootGrid.Focus(FocusState.Programmatic);
            Render();
            UpdateHud();
        }

        private void ResetPositions()
        {
            _player.X = 370;
            _player.Y = FloorY - CarHeight;
            _player.VX = 0;
            _player.VY = 0;
            _player.Facing = 1;
            _player.OnGround = true;
            _player.Boosting = false;

            _ai.X = 1120;
            _ai.Y = FloorY - CarHeight;
            _ai.VX = 0;
            _ai.VY = 0;
            _ai.Facing = -1;
            _ai.OnGround = true;
            _ai.Boosting = false;
            _aiTargetX = _ai.X + CarWidth / 2;
            _aiDecisionTimer = 0;
            _aiWantJump = false;
            _aiWantBoost = false;

            _ballX = ArenaWidth / 2;
            _ballY = FloorY - _ballRadius;
            _ballVX = 0;
            _ballVY = 0;
        }

        private void StartCountdown()
        {
            _state = GameState.Countdown;
            _countdownTimer = 2.1;
            MessageText.Text = "3";
        }

        private void PauseGame(bool controllerLost)
        {
            if (_state != GameState.Playing && _state != GameState.Countdown)
            {
                return;
            }
            _stateBeforePause = _state;
            _state = GameState.Paused;
            PauseTitleText.Text = "Pauze";
            PauseInfoText.Text = controllerLost
                ? "Controller weggevallen. Verbind hem opnieuw en hervat daarna."
                : "Even ademhalen, kikkerheld.";
            PausePanel.Visibility = Visibility.Visible;
            ClearKeys();
            ResumeButton.Focus(FocusState.Programmatic);
        }

        private void Resume_Click(object sender, RoutedEventArgs e)
        {
            ResumeGame();
        }

        private void ResumeGame()
        {
            if (_state != GameState.Paused)
            {
                return;
            }
            PausePanel.Visibility = Visibility.Collapsed;
            _state = _stateBeforePause;
            ClearKeys();
            _stopwatch.Restart();
            RootGrid.Focus(FocusState.Programmatic);
        }

        private void ToMods_Click(object sender, RoutedEventArgs e)
        {
            _state = GameState.Menu;
            PausePanel.Visibility = Visibility.Collapsed;
            EndPanel.Visibility = Visibility.Collapsed;
            MenuPanel.Visibility = Visibility.Visible;
            MessageText.Text = "";
            _playerScore = 0;
            _aiScore = 0;
            _goldenGoal = false;
            ApplyMods();
            ResetPositions();
            UpdateModButtons();
            Render();
            UpdateHud();
            StartButton.Focus(FocusState.Programmatic);
        }

        private void GoalScored(bool playerScored)
        {
            if (playerScored)
            {
                _playerScore++;
                MessageText.Text = "GOAL! Jij scoort!";
            }
            else
            {
                _aiScore++;
                MessageText.Text = "GOAL! AI scoort";
            }
            _pendingEnd = _goldenGoal;
            _goalMessageTimer = 1.7;
            _state = GameState.GoalMessage;
            UpdateHud();
        }

        private void EndMatch()
        {
            _state = GameState.Ended;
            MessageText.Text = "";
            if (_playerScore > _aiScore)
            {
                EndTitleText.Text = "Je wint, kikkerheld!";
            }
            else if (_aiScore > _playerScore)
            {
                EndTitleText.Text = "AI wint deze keer";
            }
            else
            {
                EndTitleText.Text = "Gelijkspel!";
            }
            EndScoreText.Text = "JIJ " + _playerScore + " - " + _aiScore + " AI";
            EndPanel.Visibility = Visibility.Visible;
            PlayAgainButton.Focus(FocusState.Programmatic);
        }

        // ---------- Invoer ----------

        private void ClearKeys()
        {
            _keyLeft = false;
            _keyRight = false;
            _keyBoost = false;
            _jumpQueued = false;
        }

        private void Page_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            bool repeat = e.KeyStatus.RepeatCount > 1;
            switch (e.Key)
            {
                case VirtualKey.Left:
                case VirtualKey.A:
                    _keyLeft = true;
                    break;
                case VirtualKey.Right:
                case VirtualKey.D:
                    _keyRight = true;
                    break;
                case VirtualKey.LeftShift:
                case VirtualKey.RightShift:
                    _keyBoost = true;
                    break;
                case VirtualKey.Space:
                    if ((_state == GameState.Playing || _state == GameState.Countdown) && !repeat)
                    {
                        _jumpQueued = true;
                        e.Handled = true;
                    }
                    break;
                case VirtualKey.P:
                case VirtualKey.Escape:
                    if (!repeat)
                    {
                        if (_state == GameState.Playing || _state == GameState.Countdown)
                        {
                            PauseGame(false);
                            e.Handled = true;
                        }
                        else if (_state == GameState.Paused)
                        {
                            ResumeGame();
                            e.Handled = true;
                        }
                    }
                    break;
                case VirtualKey.R:
                    if (!repeat && (_state == GameState.Playing ||
                                    _state == GameState.Countdown ||
                                    _state == GameState.Paused))
                    {
                        StartMatch();
                        e.Handled = true;
                    }
                    break;
            }
        }

        private void Page_KeyUp(object sender, KeyRoutedEventArgs e)
        {
            switch (e.Key)
            {
                case VirtualKey.Left:
                case VirtualKey.A:
                    _keyLeft = false;
                    break;
                case VirtualKey.Right:
                case VirtualKey.D:
                    _keyRight = false;
                    break;
                case VirtualKey.LeftShift:
                case VirtualKey.RightShift:
                    _keyBoost = false;
                    break;
            }
        }

        private void PollGamepad()
        {
            if (Gamepad.Gamepads.Count > 0)
            {
                GamepadReading reading = Gamepad.Gamepads[0].GetCurrentReading();
                _padButtons = reading.Buttons;
                _padStickX = reading.LeftThumbstickX;
            }
            else
            {
                _padButtons = GamepadButtons.None;
                _padStickX = 0;
            }
        }

        private bool PadEdge(GamepadButtons button)
        {
            return (_padButtons & button) == button &&
                   (_prevPadButtons & button) != button;
        }

        private bool PadHeld(GamepadButtons button)
        {
            return (_padButtons & button) == button;
        }

        private double PlayerInputX()
        {
            double input = 0;
            if (Math.Abs(_padStickX) > 0.2)
            {
                input = _padStickX;
            }
            if (PadHeld(GamepadButtons.DPadLeft) || _keyLeft)
            {
                input = -1;
            }
            if (PadHeld(GamepadButtons.DPadRight) || _keyRight)
            {
                input = 1;
            }
            return Math.Max(-1, Math.Min(1, input));
        }

        // ---------- Game-loop ----------

        private void Timer_Tick(object sender, object e)
        {
            double dt = _stopwatch.Elapsed.TotalSeconds;
            _stopwatch.Restart();
            if (dt <= 0)
            {
                dt = 0.016;
            }
            if (dt > 0.033)
            {
                dt = 0.033;
            }

            PollGamepad();

            if (_state == GameState.Playing || _state == GameState.Countdown)
            {
                if (PadEdge(GamepadButtons.Menu))
                {
                    PauseGame(false);
                }
                else if (PadEdge(GamepadButtons.View))
                {
                    StartMatch();
                }
            }
            else if (_state == GameState.Paused)
            {
                if (PadEdge(GamepadButtons.Menu))
                {
                    ResumeGame();
                }
                else if (PadEdge(GamepadButtons.View))
                {
                    StartMatch();
                }
            }

            switch (_state)
            {
                case GameState.Countdown:
                    _countdownTimer -= dt;
                    if (_countdownTimer <= 0)
                    {
                        _state = GameState.Playing;
                        MessageText.Text = "GO!";
                        _messageTimer = 0.6;
                    }
                    else
                    {
                        int count = (int)Math.Ceiling(_countdownTimer / 0.7);
                        if (count < 1) count = 1;
                        if (count > 3) count = 3;
                        MessageText.Text = count.ToString(CultureInfo.InvariantCulture);
                    }
                    break;

                case GameState.Playing:
                    UpdatePlaying(dt);
                    break;

                case GameState.GoalMessage:
                    _goalMessageTimer -= dt;
                    if (_goalMessageTimer <= 0)
                    {
                        if (_pendingEnd)
                        {
                            EndMatch();
                        }
                        else
                        {
                            ResetPositions();
                            StartCountdown();
                        }
                    }
                    break;
            }

            if (_state != GameState.Playing)
            {
                _jumpQueued = false;
            }

            Render();
            UpdateHud();
            _prevPadButtons = _padButtons;
        }

        private void UpdatePlaying(double dt)
        {
            if (_messageTimer > 0)
            {
                _messageTimer -= dt;
                if (_messageTimer <= 0)
                {
                    MessageText.Text = "";
                }
            }

            if (!_goldenGoal)
            {
                _timeLeft -= dt;
                if (_timeLeft <= 0)
                {
                    _timeLeft = 0;
                    if (_playerScore == _aiScore)
                    {
                        _goldenGoal = true;
                        MessageText.Text = "GOLDEN GOAL!";
                        _messageTimer = 1.4;
                    }
                    else
                    {
                        EndMatch();
                        return;
                    }
                }
            }

            bool jump = PadEdge(GamepadButtons.A) || _jumpQueued;
            _jumpQueued = false;
            bool boost = PadHeld(GamepadButtons.B) ||
                         PadHeld(GamepadButtons.RightShoulder) ||
                         _keyBoost;

            UpdateCar(_player, PlayerInputX(), jump, boost,
                      CarSpeedValues[_carSpeedIndex], dt);
            UpdateAi(dt);
            UpdateBall(dt);
            CollideCarBall(_player);
            CollideCarBall(_ai);
            CollideCars();
            UpdatePads(dt);

            // Goal rechts = AI-goal, dus punt voor de speler.
            // Goal links = jouw goal, dus punt voor de AI.
            if (_ballX > ArenaWidth - 44 && _ballY > GoalTopY)
            {
                GoalScored(true);
            }
            else if (_ballX < 44 && _ballY > GoalTopY)
            {
                GoalScored(false);
            }
        }

        private void UpdateCar(Car car, double inputX, bool jump, bool boostHeld,
                               double maxSpeed, double dt)
        {
            if (car.KickCooldown > 0)
            {
                car.KickCooldown -= dt;
            }

            if (Math.Abs(inputX) > 0.05)
            {
                car.Facing = inputX > 0 ? 1 : -1;
                double accel = car.OnGround ? 2600 : 1500;
                car.VX += inputX * accel * dt;
            }
            else if (car.OnGround)
            {
                car.VX = Approach(car.VX, 0, 2600 * dt);
            }

            car.Boosting = false;
            if (boostHeld && car.Boost > 0)
            {
                int direction = Math.Abs(inputX) > 0.05
                    ? (inputX > 0 ? 1 : -1)
                    : car.Facing;
                car.VX += direction * 3400 * dt;
                car.Boost = Math.Max(0, car.Boost - 45 * dt);
                car.Boosting = true;
            }
            else
            {
                car.Boost = Math.Min(100, car.Boost + 6 * dt);
            }

            double speedLimit = car.Boosting ? 840 : maxSpeed;
            if (Math.Abs(car.VX) > speedLimit)
            {
                double slowed = Math.Abs(car.VX) - 1800 * dt;
                car.VX = Math.Sign(car.VX) * Math.Max(speedLimit, slowed);
            }
            if (Math.Abs(car.VX) > 900)
            {
                car.VX = Math.Sign(car.VX) * 900;
            }

            if (jump && car.OnGround)
            {
                car.VY = -1020;
                car.OnGround = false;
            }

            car.VY += _gravity * dt;
            if (car.VY > 1400)
            {
                car.VY = 1400;
            }

            car.X += car.VX * dt;
            car.Y += car.VY * dt;

            if (car.X < CarMinX)
            {
                car.X = CarMinX;
                car.VX = Math.Abs(car.VX) > 200 ? -car.VX * 0.25 : 0;
            }
            if (car.X > CarMaxX)
            {
                car.X = CarMaxX;
                car.VX = Math.Abs(car.VX) > 200 ? -car.VX * 0.25 : 0;
            }
            if (car.Y < CeilingY)
            {
                car.Y = CeilingY;
                if (car.VY < 0)
                {
                    car.VY = 0;
                }
            }

            double floorCarY = FloorY - CarHeight;
            if (car.Y >= floorCarY)
            {
                car.Y = floorCarY;
                car.VY = 0;
                car.OnGround = true;
            }
            else
            {
                car.OnGround = false;
            }
        }

        private static double Approach(double value, double target, double maxDelta)
        {
            if (value < target)
            {
                return Math.Min(value + maxDelta, target);
            }
            return Math.Max(value - maxDelta, target);
        }

        // ---------- AI ----------
        // De AI verdedigt de rechter goal en valt aan naar links.
        // Eerlijk speelbaar: beperkte snelheid, reactietijd tussen
        // beslissingen en springen lukt niet altijd.

        private void UpdateAi(double dt)
        {
            if (_aiJumpCooldown > 0)
            {
                _aiJumpCooldown -= dt;
            }

            _aiDecisionTimer -= dt;
            if (_aiDecisionTimer <= 0)
            {
                _aiDecisionTimer = AiReactionValues[_aiIndex];
                DecideAi();
            }

            double centerX = _ai.X + CarWidth / 2;
            double diff = _aiTargetX - centerX;
            double inputX = 0;
            if (Math.Abs(diff) > 18)
            {
                inputX = Math.Max(-1, Math.Min(1, diff / 110.0));
            }

            bool jump = false;
            if (_aiWantJump && _ai.OnGround && _aiJumpCooldown <= 0)
            {
                jump = true;
                _aiWantJump = false;
                _aiJumpCooldown = 0.9;
            }

            UpdateCar(_ai, inputX, jump, _aiWantBoost,
                      AiMaxSpeedValues[_aiIndex], dt);
        }

        private void DecideAi()
        {
            double centerX = _ai.X + CarWidth / 2;
            bool ballNearAiGoal = _ballX > ArenaWidth - 540;
            bool ballComingToAiGoal = _ballVX > 260 && _ballX > ArenaWidth - 900;
            bool ballFarLeft = _ballX < ArenaWidth - 1180 && _aiIndex < 2;

            bool mustDefend = ballNearAiGoal || ballComingToAiGoal;
            if (ballFarLeft && !mustDefend)
            {
                // Niet bij jouw goal kamperen: terug naar een
                // verdedigende positie rond het midden-rechts.
                _aiTargetX = ArenaWidth - 460;
            }
            else
            {
                // Rechts van de bal komen, zodat de AI hem naar links
                // (richting jouw goal) kan schieten of wegwerken.
                _aiTargetX = _ballX + 85;
                if (_aiTargetX > CarMaxX + CarWidth / 2)
                {
                    _aiTargetX = CarMaxX + CarWidth / 2;
                }
            }

            bool ballAbove = _ballY < _ai.Y - 30;
            bool ballClose = Math.Abs(_ballX - centerX) < 170;
            _aiWantJump = ballAbove && ballClose &&
                          _random.NextDouble() < AiJumpChanceValues[_aiIndex];

            _aiWantBoost = Math.Abs(_aiTargetX - centerX) > 430 && _ai.Boost > 25;
        }

        // ---------- Bal ----------

        private void UpdateBall(double dt)
        {
            _ballVY += _gravity * dt;
            if (_ballVY > 1500)
            {
                _ballVY = 1500;
            }
            _ballVX *= (1 - 0.08 * dt);

            _ballX += _ballVX * dt;
            _ballY += _ballVY * dt;

            // Vloer
            if (_ballY + _ballRadius > FloorY)
            {
                _ballY = FloorY - _ballRadius;
                if (_ballVY > 90)
                {
                    _ballVY = -_ballVY * 0.72;
                }
                else if (_ballVY > 0)
                {
                    _ballVY = 0;
                }
                _ballVX = Approach(_ballVX, 0, 420 * dt);
            }

            // Plafond
            if (_ballY - _ballRadius < CeilingY)
            {
                _ballY = CeilingY + _ballRadius;
                if (_ballVY < 0)
                {
                    _ballVY = -_ballVY * 0.8;
                }
            }

            // Crossbars van beide goals
            CollideBallRect(16, 586, 84, 14);
            CollideBallRect(1500, 586, 84, 14);

            // Muren, behalve bij de goal-openingen onderin
            bool inGoalOpening = _ballY > GoalTopY;
            if (!inGoalOpening)
            {
                if (_ballX - _ballRadius < 24)
                {
                    _ballX = 24 + _ballRadius;
                    if (_ballVX < 0)
                    {
                        _ballVX = -_ballVX * 0.82;
                    }
                }
                if (_ballX + _ballRadius > ArenaWidth - 24)
                {
                    _ballX = ArenaWidth - 24 - _ballRadius;
                    if (_ballVX > 0)
                    {
                        _ballVX = -_ballVX * 0.82;
                    }
                }
            }
        }

        private void CollideBallRect(double rectX, double rectY,
                                     double rectWidth, double rectHeight)
        {
            double closestX = Math.Max(rectX, Math.Min(_ballX, rectX + rectWidth));
            double closestY = Math.Max(rectY, Math.Min(_ballY, rectY + rectHeight));
            double dx = _ballX - closestX;
            double dy = _ballY - closestY;
            double distSq = dx * dx + dy * dy;
            if (distSq >= _ballRadius * _ballRadius || distSq <= 0.0001)
            {
                return;
            }
            double dist = Math.Sqrt(distSq);
            double nx = dx / dist;
            double ny = dy / dist;
            _ballX = closestX + nx * _ballRadius;
            _ballY = closestY + ny * _ballRadius;
            double vn = _ballVX * nx + _ballVY * ny;
            if (vn < 0)
            {
                _ballVX -= 1.8 * vn * nx;
                _ballVY -= 1.8 * vn * ny;
            }
        }

        private void CollideCarBall(Car car)
        {
            double closestX = Math.Max(car.X, Math.Min(_ballX, car.X + CarWidth));
            double closestY = Math.Max(car.Y, Math.Min(_ballY, car.Y + CarHeight));
            double dx = _ballX - closestX;
            double dy = _ballY - closestY;
            double distSq = dx * dx + dy * dy;
            if (distSq >= _ballRadius * _ballRadius)
            {
                return;
            }

            double nx;
            double ny;
            double dist = Math.Sqrt(distSq);
            if (dist < 0.001)
            {
                // Balcentrum in de auto: duw omhoog eruit.
                nx = 0;
                ny = -1;
                _ballY = car.Y - _ballRadius;
            }
            else
            {
                nx = dx / dist;
                ny = dy / dist;
                _ballX = closestX + nx * _ballRadius;
                _ballY = closestY + ny * _ballRadius;
            }

            double relVn = (_ballVX - car.VX) * nx + (_ballVY - car.VY) * ny;
            if (relVn < 0)
            {
                _ballVX -= 1.85 * relVn * nx;
                _ballVY -= 1.85 * relVn * ny;
            }

            // Schot-impuls op basis van raakpositie en autosnelheid,
            // met cooldown zodat hij niet elke tick optelt.
            if (car.KickCooldown <= 0)
            {
                double kick = 250 + (car.Boosting ? 280 : 0);
                _ballVX += nx * kick + car.VX * 0.35;
                _ballVY += ny * kick + car.VY * 0.25;
                if (car.OnGround && ny > -0.4)
                {
                    // Chip-schot: bal komt los van de vloer.
                    _ballVY -= 170;
                }
                car.KickCooldown = 0.22;
            }

            double speed = Math.Sqrt(_ballVX * _ballVX + _ballVY * _ballVY);
            if (speed > 1450)
            {
                _ballVX = _ballVX / speed * 1450;
                _ballVY = _ballVY / speed * 1450;
            }
        }

        private void CollideCars()
        {
            bool overlapX = _player.X < _ai.X + CarWidth &&
                            _ai.X < _player.X + CarWidth;
            bool overlapY = _player.Y < _ai.Y + CarHeight &&
                            _ai.Y < _player.Y + CarHeight;
            if (!overlapX || !overlapY)
            {
                return;
            }

            double playerCenter = _player.X + CarWidth / 2;
            double aiCenter = _ai.X + CarWidth / 2;
            double overlap = CarWidth - Math.Abs(playerCenter - aiCenter);
            if (overlap <= 0)
            {
                return;
            }
            double direction = playerCenter < aiCenter ? -1 : 1;
            _player.X += direction * overlap / 2;
            _ai.X -= direction * overlap / 2;
            _player.X = Math.Max(CarMinX, Math.Min(CarMaxX, _player.X));
            _ai.X = Math.Max(CarMinX, Math.Min(CarMaxX, _ai.X));

            double playerVX = _player.VX;
            _player.VX = _ai.VX * 0.6;
            _ai.VX = playerVX * 0.6;
        }

        private void UpdatePads(double dt)
        {
            for (int i = 0; i < _padActive.Length; i++)
            {
                if (!_padActive[i])
                {
                    _padTimer[i] -= dt;
                    if (_padTimer[i] <= 0)
                    {
                        _padActive[i] = true;
                        _padEllipses[i].Opacity = 1.0;
                    }
                    continue;
                }

                if (CarTouchesPad(_player, _padX[i]) && _player.Boost < 100)
                {
                    _player.Boost = Math.Min(100, _player.Boost + 38);
                    DeactivatePad(i);
                }
                else if (CarTouchesPad(_ai, _padX[i]) && _ai.Boost < 100)
                {
                    _ai.Boost = Math.Min(100, _ai.Boost + 38);
                    DeactivatePad(i);
                }
            }
        }

        private static bool CarTouchesPad(Car car, double padCenterX)
        {
            bool overlapX = car.X < padCenterX + 32 &&
                            padCenterX - 32 < car.X + CarWidth;
            bool nearFloor = car.Y + CarHeight > FloorY - 26;
            return overlapX && nearFloor;
        }

        private void DeactivatePad(int index)
        {
            _padActive[index] = false;
            _padTimer[index] = 6;
            _padEllipses[index].Opacity = 0.15;
        }

        // ---------- Tekenen en HUD ----------

        private void Render()
        {
            Canvas.SetLeft(PlayerCar, _player.X);
            Canvas.SetTop(PlayerCar, _player.Y);
            PlayerFlip.ScaleX = _player.Facing;
            PlayerTilt.Angle = _player.OnGround
                ? 0
                : Math.Max(-12, Math.Min(12, _player.VY * 0.01));

            Canvas.SetLeft(AiCar, _ai.X);
            Canvas.SetTop(AiCar, _ai.Y);
            AiFlip.ScaleX = _ai.Facing;
            AiTilt.Angle = _ai.OnGround
                ? 0
                : Math.Max(-12, Math.Min(12, _ai.VY * 0.01));

            Canvas.SetLeft(BallEllipse, _ballX - _ballRadius);
            Canvas.SetTop(BallEllipse, _ballY - _ballRadius);
        }

        private void UpdateHud()
        {
            ScoreText.Text = "JIJ " + _playerScore + " - " + _aiScore + " AI";
            if (_goldenGoal)
            {
                TimerText.Text = "GG";
            }
            else
            {
                int seconds = (int)Math.Ceiling(_timeLeft);
                if (seconds < 0)
                {
                    seconds = 0;
                }
                TimerText.Text = (seconds / 60).ToString(CultureInfo.InvariantCulture) +
                    ":" + (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
            }
            BoostFill.Width = 416 * Math.Max(0, Math.Min(100, _player.Boost)) / 100.0;
        }
    }
}
