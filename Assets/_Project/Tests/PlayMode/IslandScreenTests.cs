using System.Collections;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Game;
using ResortEmpire.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// The Game scene through its UI: the island with 3 buildings and their indicators (OUR-31, OUR-48, OUR-50),
    /// the forecast (OUR-33) and Welcome Guests (OUR-27). Time is driven with Tick() so tests run fast.
    /// </summary>
    public class IslandScreenTests
    {
        private GameController _controller;
        private GreyboxUI _ui;
        private IslandView _island;

        private float _savedServiceTime;
        private float _savedUtilizationEmpty;
        private bool _savedSuddenRush;
        private int _savedSuddenRushWave;
        private int _savedStartingCoins;

        private ResortGame Game => _controller.Game;

        /// <summary>
        /// Stops the Core from serving anyone, so guests stay in their buildings and queues build up. The config is
        /// the real asset, so <see cref="RestoreServiceTime"/> puts the value back.
        /// </summary>
        private void PauseService() => Game.Config.wave.serviceTime = 1_000_000f;

        /// <summary>A building without a Worker serves at full speed, so nobody is delayed by slow service (restored in TearDown).</summary>
        private void TurnOffSlowService() => Game.Config.wave.utilizationEmpty = Game.Config.wave.utilizationStaffed;

        /// <summary>The icon, the bar and the state label share the state's color (Figma S2).</summary>
        private static void AssertRowColor(NeedRowView row, Color expected)
        {
            Assert.AreEqual(expected, row.IconColor, "Icon color.");
            Assert.AreEqual(expected, row.BarColor, "Bar color.");
            Assert.AreEqual(expected, row.StateColor, "State label color.");
        }

        [UnitySetUp]
        public IEnumerator LoadGameScene()
        {
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null; // Start() builds the UI
            yield return null; // first LateUpdate refreshes views

            _controller = Object.FindAnyObjectByType<GameController>();
            _ui = Object.FindAnyObjectByType<GreyboxUI>();
            _island = Object.FindAnyObjectByType<IslandView>();
            Assert.IsNotNull(_controller, "Game scene has no GameController.");
            Assert.IsNotNull(_ui, "Game scene has no GreyboxUI.");
            Assert.IsNotNull(_island, "Game scene has no IslandView.");
            _controller.SimulationSpeed = 0f; // tests drive time themselves
            _savedServiceTime = Game.Config.wave.serviceTime;
            _savedUtilizationEmpty = Game.Config.wave.utilizationEmpty;

            // A Sudden rush adds guests; tests that count arrivals need the plain wave. The Sudden rush tests turn it
            // back on. The config is the real asset, so TearDown restores the values.
            _savedSuddenRush = Game.Config.wave.suddenRushEnabled;
            _savedSuddenRushWave = Game.Config.wave.suddenRushWave;
            Game.Config.wave.suddenRushEnabled = false;
            _savedStartingCoins = Game.Config.coins.startingCoins;
        }

        [TearDown]
        public void RestoreServiceTime()
        {
            if (_controller == null) return;
            _controller.Game.Config.wave.serviceTime = _savedServiceTime;
            _controller.Game.Config.wave.utilizationEmpty = _savedUtilizationEmpty;
            _controller.Game.Config.wave.suddenRushEnabled = _savedSuddenRush;
            _controller.Game.Config.wave.suddenRushWave = _savedSuddenRushWave;
            _controller.Game.Config.coins.startingCoins = _savedStartingCoins;
        }

        /// <summary>A new game with this many Coins to spend (the config is the real asset: TearDown restores it).</summary>
        private void NewGameWithCoins(int coins)
        {
            Game.Config.coins.startingCoins = coins;
            _controller.NewGame();
            Assert.AreEqual(coins, Game.Coins);
        }

        [UnityTest]
        public IEnumerator OUR31_IslandShowsTheThreeStartingBuildings()
        {
            yield return null;

            Assert.IsNotNull(_island.GetView(BuildingId.Reception));
            Assert.IsNotNull(_island.GetView(BuildingId.Restaurant));
            Assert.IsNotNull(_island.GetView(BuildingId.BeachBar));

            // Area unlocks (S9): their views wait hidden until wave 3 / wave 6 is complete.
            Assert.IsFalse(_island.GetView(BuildingId.Pool).gameObject.activeSelf);
            Assert.IsFalse(_island.GetView(BuildingId.Bungalows).gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator OUR48_WorkerIndicatorShowsWhoHasAWorker()
        {
            yield return null;

            Assert.IsTrue(_island.GetView(BuildingId.Reception).ShowsWorker);
            Assert.IsTrue(_island.GetView(BuildingId.BeachBar).ShowsWorker);
            Assert.IsFalse(_island.GetView(BuildingId.Restaurant).ShowsWorker);
            Assert.AreEqual("No Worker", _island.GetView(BuildingId.Restaurant).StatusText);
            Assert.AreEqual(string.Empty, _island.GetView(BuildingId.Reception).StatusText);
        }

        [UnityTest]
        public IEnumerator OUR50_CapacityIndicatorShowsThreeSeatsPerBuilding()
        {
            yield return null;

            foreach (BuildingId id in new[] { BuildingId.Reception, BuildingId.Restaurant, BuildingId.BeachBar })
            {
                Assert.AreEqual(3, _island.GetView(id).ShownSeats, $"{id} shows its level-1 capacity.");
            }
        }

        [UnityTest]
        public IEnumerator OUR33_ForecastIsShownBeforeTheWave()
        {
            yield return null;

            Assert.AreEqual(GamePhase.AwaitingWave, Game.Phase);
            Assert.IsTrue(_ui.Hud.ForecastVisible);
            Assert.AreEqual(3, _ui.Hud.VisibleForecastRows, "Rooms, Drinks, Food.");
            Assert.AreEqual("READY FOR GUESTS", _ui.Hud.StatusText);
        }

        [UnityTest]
        public IEnumerator OUR27_WelcomeGuestsStartsTheWave()
        {
            Assert.IsTrue(_ui.Hud.StartWaveButton.gameObject.activeInHierarchy);

            _ui.Hud.StartWaveButton.onClick.Invoke();
            yield return null;

            Assert.AreEqual(GamePhase.WaveIncoming, Game.Phase);
            Assert.AreEqual("BOAT ARRIVING", _ui.Hud.StatusText);
            Assert.IsFalse(_ui.Hud.StartWaveButton.gameObject.activeInHierarchy);
            Assert.IsFalse(_ui.Hud.ForecastVisible);

            Game.Tick(Game.Config.wave.incomingDuration + 30);
            yield return null;

            Assert.AreEqual(GamePhase.WaveActive, Game.Phase);
            Assert.AreEqual("WAVE 1 IN PROGRESS", _ui.Hud.StatusText);
        }

        [UnityTest]
        public IEnumerator GuestsWalkFromTheDockToTheirBuilding()
        {
            GuestCrowdView guests = _island.Guests;
            Assert.IsNotNull(guests, "The island has no walking guests.");

            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 12);
            yield return null;

            Assert.AreEqual(1, guests.SpawnedCount, "Guest 1 (Rooms + Drinks) steps off at 11.25 s.");
            Assert.AreEqual(1, guests.WalkingCount);

            SpriteRenderer walker = guests.GetComponentInChildren<SpriteRenderer>();
            Assert.IsNotNull(walker.sprite, "Guests are drawn with the baked walk frames.");
            Vector3 start = walker.transform.position;
            for (int i = 0; i < 20; i++) yield return null;
            Assert.AreNotEqual(start, walker.transform.position, "Guests walk.");
        }

        [UnityTest]
        public IEnumerator ASeatFillsOnlyWhenTheGuestGetsThere()
        {
            GuestCrowdView guests = _island.Guests;
            BuildingView reception = _island.GetView(BuildingId.Reception);

            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 11.3); // unit 0 arrives at 11.25 s, served at 11.58 s
            yield return null;

            Assert.AreEqual(1, Game.GetSeatedCount(BuildingId.Reception), "The Core seats the unit on arrival.");
            Assert.AreEqual(0, reception.ShownSeated, "The seat stays free while the guest is still walking.");

            guests.FastForward(15f);
            yield return null;

            Assert.AreEqual(1, reception.ShownSeated, "The seat fills when the guest walks in.");
        }

        [UnityTest]
        public IEnumerator OUR45_TappingABuildingFindsIt()
        {
            yield return null;

            foreach (BuildingId id in new[] { BuildingId.Reception, BuildingId.Restaurant, BuildingId.BeachBar })
            {
                BuildingView view = _island.GetView(id);
                Assert.AreSame(view, _island.GetBuildingAt(view.transform.position), $"A tap on the {id} finds it.");
            }

            Assert.IsNull(_island.GetBuildingAt(new Vector2(500f, 500f)), "A tap on the sea finds nothing.");
        }

        [UnityTest]
        public IEnumerator OUR45_TheSheetMovesAWorkerToTheEmptyBuilding()
        {
            yield return null;
            BuildingView restaurant = _island.GetView(BuildingId.Restaurant);
            BuildingView reception = _island.GetView(BuildingId.Reception);
            Assert.IsFalse(restaurant.ShowsWorker);

            _ui.OpenWorkerAllocation(BuildingId.Restaurant);
            yield return null;

            Assert.IsTrue(_ui.Workers.IsOpen);
            Assert.AreEqual(2, _ui.Workers.Options.Count, "Take from Reception / Take from Beach Bar.");
            StringAssert.StartsWith("TAKE FROM RECEPTION", _ui.Workers.Options[0].GetComponentInChildren<TMPro.TMP_Text>().text);
            StringAssert.Contains("Reception will be left without a Worker", _ui.Workers.Options[0].GetComponentInChildren<TMPro.TMP_Text>().text);

            _ui.Workers.Options[0].onClick.Invoke();
            yield return null;

            Assert.IsFalse(_ui.Workers.IsOpen, "Moving is instant: the sheet closes.");
            Assert.IsTrue(restaurant.ShowsWorker, "The W badge moved to the Restaurant ...");
            Assert.IsFalse(reception.ShowsWorker, "... and the Reception shows No Worker.");
            Assert.AreEqual("No Worker", reception.StatusText);
        }

        [UnityTest]
        public IEnumerator OUR45_WorkersCanBeMovedDuringTheWave()
        {
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 30);
            yield return null;

            _ui.OpenWorkerAllocation(BuildingId.BeachBar);
            yield return null;
            Assert.AreEqual(1, _ui.Workers.Options.Count, "Move to Restaurant.");
            StringAssert.StartsWith("MOVE TO RESTAURANT", _ui.Workers.Options[0].GetComponentInChildren<TMPro.TMP_Text>().text);

            _ui.Workers.Options[0].onClick.Invoke();
            yield return null;

            Assert.IsTrue(_island.GetView(BuildingId.Restaurant).ShowsWorker);
            Assert.IsFalse(_island.GetView(BuildingId.BeachBar).ShowsWorker);
        }

        [UnityTest]
        public IEnumerator AGuestStaysInItsFirstBuildingUntilItIsServed()
        {
            GuestCrowdView guests = _island.Guests;

            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 11.3); // Rooms unit 0 seated at 11.25 s, served at 23.25 s
            yield return null;
            guests.FastForward(20f);
            yield return null;

            Assert.AreEqual(2, guests.Plan.Guests[0].Count, "Guest 1 needs Rooms and Drinks.");
            Assert.AreEqual(1, guests.GetDeliveredCount(NeedId.Rooms), "It went into the Reception ...");
            Assert.AreEqual(0, guests.GetDeliveredCount(NeedId.Drinks), "... and waits there until it is served.");
            Assert.AreEqual(1, guests.InsideCount);
            Assert.AreEqual(0, guests.WalkingCount);

            Game.CurrentWave.FinishService(NeedId.Rooms); // OUR-46: served (12 s after sitting down)
            yield return null;
            guests.FastForward(0.1f);

            Assert.AreEqual(0, guests.InsideCount, "Served: it leaves the Reception ...");
            Assert.AreEqual(1, guests.WalkingCount, "... and walks on to the Beach Bar.");
            yield return null;
            Assert.AreEqual(0, _island.GetView(BuildingId.Reception).ShownSeated, "Its seat square empties when it walks out.");
        }

        [UnityTest]
        public IEnumerator AGuestWalkingOutShowsAMoodBubbleForAMoment()
        {
            GuestCrowdView guests = _island.Guests;

            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 11.3); // Rooms unit 0 finds a free seat at 11.25 s
            yield return null;
            guests.FastForward(20f);
            yield return null;
            Assert.IsEmpty(guests.GetShownMoods(), "No bubble while the guest is inside.");

            Game.CurrentWave.FinishService(NeedId.Rooms);
            yield return null;
            guests.FastForward(0.1f);

            CollectionAssert.AreEqual(new[] { GuestMood.Happy }, guests.GetShownMoods(),
                "It sat down at once, so it walks out smiling.");
            SpriteRenderer bubble = guests.GetComponentsInChildren<SpriteRenderer>().Single(r => r.name == "MoodBubble");
            Assert.AreEqual(MoodBubbleArt.Get(GuestMood.Happy), bubble.sprite, "The bubble shows the smiling face.");

            guests.FastForward(3f);
            yield return null;
            Assert.IsEmpty(guests.GetShownMoods(), "The bubble goes away after a moment.");
        }

        [UnityTest]
        public IEnumerator SatisfactionBar_FillsAndAGuestCommentsAsItWalksOut()
        {
            GuestCrowdView guests = _island.Guests;
            SatisfactionMeterView meter = _ui.Needs.Satisfaction;

            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 11.3); // Rooms unit 0 finds a free seat at 11.25 s
            yield return null;
            guests.FastForward(20f);
            yield return null;

            Assert.IsTrue(_ui.Needs.IsVisible);
            Assert.IsFalse(meter.HasValue, "Nobody has walked out yet: no value ...");
            Assert.AreEqual("-", meter.ValueText);
            Assert.AreEqual(0f, meter.BarFraction);
            Assert.AreEqual(GameText.NoGuestFeedbackYet, meter.CommentText, "... and no guest has said anything.");
            Assert.IsNull(meter.CommentFace);
            float[] thresholds = Game.Config.satisfaction.ratingThresholds;
            Assert.AreEqual(5, meter.MarkCount, "A mark for every star tier, 1 to 5.");
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(i + 1, meter.GetMarkTier(i));
                Assert.AreEqual(thresholds[i] / 100f, meter.GetMarkFraction(i), 1e-3f, "Marks at the config's 1 to 5 star thresholds.");
            }

            Game.CurrentWave.FinishService(NeedId.Rooms);
            yield return null;
            guests.FastForward(0.1f);
            yield return null;

            Assert.IsTrue(meter.HasValue);
            Assert.AreEqual("100%", meter.ValueText, "It sat down at once: full satisfaction so far.");
            Assert.AreEqual(1f, meter.BarFraction, 1e-4f);
            Assert.AreEqual(5, meter.EarnedStars);
            Assert.AreEqual(MoodBubbleArt.Get(GuestMood.Happy), meter.CommentFace, "The comment has the same face as the bubble.");
            Assert.AreEqual(GameText.GuestFeedback(Game, NeedId.Rooms, GuestMood.Happy, 1), meter.CommentText, "A glad comment about the Reception.");
        }

        [UnityTest]
        public IEnumerator SatisfactionBar_EndsOnTheRatingOfWaveComplete()
        {
            int savedFood = Game.Config.waves[0].food;
            Game.Config.waves[0].food = 30; // a big Food demand on the empty Restaurant
            try
            {
                Game.StartWave();
                Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer + 600);
                yield return null;
                _island.Guests.FastForward(600f);
                yield return null;
                yield return null;
                Assert.AreEqual(GamePhase.WaveComplete, Game.Phase);

                Assert.IsTrue(_island.Guests.TryGetShownSatisfaction(out double shown));
                Assert.AreEqual(Game.LastWaveResult.Satisfaction, shown, 1e-6, "Everyone walked out: the bar shows the wave's result.");
                _ui.Needs.Satisfaction.Refresh(Game, _island.Guests); // the panel is already hidden behind Wave Complete
                Assert.AreEqual((int)Game.LastWaveResult.Rating, _ui.Needs.Satisfaction.EarnedStars, "Same stars as Wave Complete.");
                Assert.AreEqual(GreyboxPalette.NeedBottleneck, _ui.Needs.Satisfaction.BarColor, "Below 3 stars the bar is red.");
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
            }
        }

        [UnityTest]
        public IEnumerator EveryGuestGoesToItsFirstBuildingAndWaitsToBeServed()
        {
            GuestCrowdView guests = _island.Guests;
            PauseService();

            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer);
            yield return null;
            guests.FastForward(60f);
            yield return null;

            Assert.AreEqual(guests.Plan.Guests.Count, guests.SpawnedCount, "Every guest stepped off the boat.");
            Assert.AreEqual(0, guests.WalkingCount, "Every guest is inside its first building.");

            foreach (BuildingId id in new[] { BuildingId.Reception, BuildingId.Restaurant, BuildingId.BeachBar })
            {
                NeedId need = Game.GetBuilding(id).Need;
                int firstVisits = guests.Plan.Guests.Count(g => g.Visits[0].Need == need);
                BuildingView view = _island.GetView(id);

                Assert.AreEqual(firstVisits, guests.GetDeliveredCount(need), $"{id}: guests whose first need is {need}.");
                Assert.AreEqual(Mathf.Min(3, firstVisits), view.ShownSeated, $"{id}: seats taken by those guests.");
                Assert.AreEqual(Mathf.Max(0, firstVisits - 3), view.ShownWaiting, $"{id}: queue squares for the guests beyond its seats.");
            }
        }

        [UnityTest]
        public IEnumerator OUR37_ThePanelReplacesTheForecastAfterWelcomeGuests()
        {
            yield return null;
            Assert.IsFalse(_ui.Needs.IsVisible, "Before the wave the side area shows the forecast.");

            _ui.Hud.StartWaveButton.onClick.Invoke();
            yield return null;

            Assert.IsTrue(_ui.Needs.IsVisible, "It opens while the boat comes in.");
            Assert.IsFalse(_ui.Hud.ForecastVisible);

            Game.Tick(Game.Config.wave.incomingDuration + 1);
            yield return null;

            Assert.IsTrue(_ui.Needs.IsVisible);
            Assert.AreEqual("WAVE 1", _ui.Needs.TitleText);
            Assert.AreEqual(3, _ui.Needs.Rows.Count(row => row.IsVisible), "Rooms, Drinks, Food.");
        }

        [UnityTest]
        public IEnumerator OUR37_RowsMatchTheNeedStatus()
        {
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration);
            PlayInLockstep(60); // the first Food guest arrives at 15 s and takes about 36 s without a Worker
            yield return null;

            var needs = new[] { NeedId.Rooms, NeedId.Drinks, NeedId.Food };
            for (int i = 0; i < needs.Length; i++)
            {
                NeedStatus status = Game.GetNeedStatus(needs[i]);
                int shown = _island.Guests.GetShownServed(needs[i]);
                NeedRowView row = _ui.Needs.Rows[i];
                Assert.Greater(shown, 0, $"{needs[i]}: someone was served and walked out by now.");
                Assert.LessOrEqual(shown, status.Served, "Never ahead of the Core.");
                StringAssert.EndsWith($"{shown}/{status.Total}", row.ProgressText);
                Assert.AreEqual((float)shown / status.Total, row.BarFraction, 0.001f);
            }
        }

        /// <summary>Plays the wave for <paramref name="seconds"/> with the guests walking in step (0.05 s steps).</summary>
        private void PlayInLockstep(double seconds)
        {
            const float step = 0.05f;
            for (double t = 0; t < seconds - 1e-9; t += step)
            {
                Game.Tick(step);
                _island.Guests.FastForward(step);
                _island.Refresh();
            }
        }

        [UnityTest]
        public IEnumerator TheNeedsPanelSaysFullOnlyWhenTheGuestsAreReallyInside()
        {
            GuestCrowdView guests = _island.Guests;
            PauseService(); // nobody leaves a seat, so the Core's seats fill up
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 40); // Drinks at 11.25, 22.5 and 33.75 s: 3 seated in the Core
            yield return null;

            Assert.AreEqual(3, Game.GetNeedStatus(NeedId.Drinks).Seated, "The Core has the Beach Bar full ...");
            Assert.AreEqual(0, guests.GetShownSeated(NeedId.Drinks), "... but the guests are still on their way.");
            NeedRowView drinks = _ui.Needs.Rows[1];
            Assert.AreEqual("0 waiting", drinks.QueueText, "No \"Full: 3/3 seats\" while nobody is there.");

            // Once guests have walked in, the row follows the Beach Bar's seat squares, never the Core's seats.
            guests.FastForward(30f);
            yield return null;

            int inside = _island.GetView(BuildingId.BeachBar).ShownSeated;
            Assert.Greater(inside, 0, "Some guests sit in the Beach Bar now.");
            Assert.AreEqual(inside == 3 ? "Full: 3/3 seats, 0 waiting" : "0 waiting", drinks.QueueText);
        }

        [UnityTest]
        public IEnumerator AQueueSquareAppearsOnlyOnceEverySeatIsTaken()
        {
            GuestCrowdView guests = _island.Guests;
            BuildingView reception = _island.GetView(BuildingId.Reception);
            PauseService();
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer); // the Core has Rooms 3 seated, 5 waiting
            yield return null;

            Assert.Greater(Game.GetNeedStatus(NeedId.Rooms).Waiting, 0, "The Core already queues Rooms guests ...");
            Assert.AreEqual(0, reception.ShownWaiting, "... but none has reached the Reception yet: no queue square.");

            // While the guests walk in, a queue square only ever shows next to three taken seats.
            for (int i = 0; i < 1200; i++)
            {
                guests.FastForward(0.05f);
                foreach (NeedId need in new[] { NeedId.Rooms, NeedId.Drinks, NeedId.Food })
                {
                    if (guests.GetShownWaiting(need) > 0)
                    {
                        Assert.AreEqual(3, guests.GetShownSeated(need), $"{need}: queue square before the seats were full");
                    }
                }
            }

            yield return null;
            Assert.Greater(reception.ShownWaiting, 0, "Once the seats are full, the next Rooms guests queue.");
            Assert.AreEqual(3, reception.ShownSeated);
        }

        [UnityTest]
        public IEnumerator TheNeedsPanelSaysAllServedOnlyOnceTheLastGuestHasWalkedOut()
        {
            GuestCrowdView guests = _island.Guests;
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration);

            // The Core is done with Rooms (the last unit arrives at 90 s and takes 12 s) ...
            while (Game.GetNeedState(NeedId.Rooms) != NeedState.Satisfied && Game.WaveTime < 200) PlayInLockstep(0.05);
            Assume.That(guests.GetShownServed(NeedId.Rooms), Is.LessThan(8), "The last Rooms guest is still in the Reception.");
            yield return null;

            // ... but the panel waits for the last guest to walk out.
            NeedRowView rooms = _ui.Needs.Rows[0];
            StringAssert.EndsWith($"{guests.GetShownServed(NeedId.Rooms)}/8", rooms.ProgressText);
            Assert.AreEqual("OK", rooms.StateText, "Not \"All served\" while the count says 7/8.");
            AssertRowColor(rooms, GreyboxPalette.NeedInProgress);

            while (guests.GetShownServed(NeedId.Rooms) < 8 && Game.WaveTime < 300) PlayInLockstep(0.05);
            yield return null;

            Assert.AreEqual("Rooms  8/8", rooms.ProgressText);
            Assert.AreEqual("All served", rooms.StateText);
            AssertRowColor(rooms, GreyboxPalette.NeedGood);
        }

        [UnityTest]
        public IEnumerator TheNeedsPanelCountsAGuestServedOnlyOnceItHasWalkedOut()
        {
            GuestCrowdView guests = _island.Guests;
            BuildingView reception = _island.GetView(BuildingId.Reception);
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration);

            // Rooms unit 0 arrives at 11.25 s and the Core serves it 12 s later, while its guest is still inside.
            while (Game.GetNeedStatus(NeedId.Rooms).Served == 0) PlayInLockstep(0.05);
            yield return null;

            Assert.AreEqual(1, Game.GetNeedStatus(NeedId.Rooms).Served, "The Core is done with the first Rooms guest ...");
            Assert.AreEqual(1, reception.ShownSeated, "... but on the island the guest still sits in the Reception ...");
            Assert.AreEqual("Rooms  0/8", _ui.Needs.Rows[0].ProgressText, "... so the panel doesn't count it yet.");
            Assert.AreEqual(0f, _ui.Needs.Rows[0].BarFraction);

            while (guests.GetShownServed(NeedId.Rooms) == 0 && Game.WaveTime < 60) PlayInLockstep(0.05);
            yield return null;

            Assert.AreEqual(0, reception.ShownSeated, "The guest walked out: its seat square is empty ...");
            Assert.AreEqual("Rooms  1/8", _ui.Needs.Rows[0].ProgressText, "... and only now the panel counts it.");
        }

        [UnityTest]
        public IEnumerator OUR37_RowsSayWhoHasAWorkerAndWhenSeatsAreFull()
        {
            PauseService();
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer);
            yield return null;
            _island.Guests.FastForward(60f); // the guests walk in; the panel counts seats the island shows taken
            yield return null;

            NeedRowView rooms = _ui.Needs.Rows[0];
            NeedRowView food = _ui.Needs.Rows[2];
            Assert.AreEqual(3, _island.GetView(BuildingId.Reception).ShownSeated, "Three guests sit in the Reception.");
            int roomsWaiting = _island.Guests.GetShownWaiting(NeedId.Rooms);
            int foodSeated = _island.Guests.GetShownSeated(NeedId.Food);
            int foodWaiting = _island.Guests.GetShownWaiting(NeedId.Food);

            Assert.AreEqual("Reception: Worker", rooms.StaffingText);
            Assert.AreEqual($"Full: 3/3 seats, {roomsWaiting} waiting", rooms.QueueText);
            Assert.AreEqual("Restaurant: No Worker (slow)", food.StaffingText, "Small or empty: the staffing line tells them apart (AC2d).");
            Assert.AreEqual(foodSeated >= 3 ? $"Full: 3/3 seats, {foodWaiting} waiting" : $"{foodWaiting} waiting", food.QueueText,
                "Full whenever every seat is taken, with or without a Worker.");
        }

        [UnityTest]
        public IEnumerator OUR38_OUR39_TheRowSaysQueueGrowingThenCatchingUp()
        {
            // Food 20 on the empty Restaurant turns into a bottleneck. The asset is restored afterwards.
            int savedFood = Game.Config.waves[0].food;
            Game.Config.waves[0].food = 20;
            try
            {
                Game.StartWave();
                Game.Tick(Game.Config.wave.incomingDuration);
                // The warning comes with the queue on the island: play in step with the walking guests until it shows.
                while (Game.WaveTime < 60 || (_island.GetView(BuildingId.Restaurant).ShownState != NeedState.Bottleneck && Game.WaveTime < 150))
                {
                    PlayInLockstep(0.05);
                }

                yield return null;
                yield return null;

                NeedRowView food = _ui.Needs.Rows[2];
                Assert.AreEqual(NeedState.Bottleneck, Game.GetNeedState(NeedId.Food));
                Assert.AreEqual("Queue growing!", food.StateText);
                AssertRowColor(food, GreyboxPalette.NeedBottleneck);
                Assert.AreEqual("OK", _ui.Needs.Rows[0].StateText, "The Reception keeps up.");
                AssertRowColor(_ui.Needs.Rows[0], GreyboxPalette.NeedInProgress);

                Game.MoveWorker(BuildingId.Reception, BuildingId.Restaurant);
                yield return null;

                Assert.AreEqual("Catching up", food.StateText, "Catching up in the same moment as the move.");
                AssertRowColor(food, GreyboxPalette.NeedGood);
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
            }
        }

        [UnityTest]
        public IEnumerator NeedIcons_TheForecastShowsEachNeedsIconInOneCalmColor()
        {
            yield return null;

            var needs = new[] { NeedId.Rooms, NeedId.Drinks, NeedId.Food };
            for (int i = 0; i < needs.Length; i++)
            {
                Image icon = _ui.Hud.GetForecastIcon(i);
                Assert.IsTrue(icon.enabled, $"{needs[i]} has an icon.");
                Assert.AreEqual($"Icon_Need_{needs[i]}", icon.sprite.name);
                Assert.AreEqual(GreyboxPalette.Ink, icon.color, "Before the wave nothing is going well or badly yet.");
            }
        }

        [UnityTest]
        public IEnumerator NeedIcons_TheNeedsPanelShowsEachNeedsIcon()
        {
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 1);
            yield return null;

            var needs = new[] { NeedId.Rooms, NeedId.Drinks, NeedId.Food };
            for (int i = 0; i < needs.Length; i++)
            {
                Assert.AreEqual($"Icon_Need_{needs[i]}", _ui.Needs.Rows[i].IconSprite.name);
                AssertRowColor(_ui.Needs.Rows[i], GreyboxPalette.NeedInProgress);
            }
        }

        [UnityTest]
        public IEnumerator NeedIcons_RelaxAndOceanViewHaveIconsToo()
        {
            yield return null;
            Assert.AreEqual("Icon_Need_Relax", UIFactory.GetNeedIcon(NeedId.Relax)?.name, "The Pool's need.");
            Assert.AreEqual("Icon_Need_OceanView", UIFactory.GetNeedIcon(NeedId.OceanView)?.name, "The Bungalows' need.");
        }

        [UnityTest]
        public IEnumerator AShortRowStillShowsTheStateAndTheQueue()
        {
            PauseService();
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 30);
            yield return null;

            // With 4 or 5 needs, or under the Sudden rush card, the rows shrink to their compact height.
            NeedRowView row = _ui.Needs.Rows[0];
            row.SetLayout(Vector2.zero, new Vector2(280f, NeedRowView.CompactHeight));
            foreach (RectTransform line in new[] { row.StateRect, row.QueueRect })
            {
                Assert.GreaterOrEqual(line.rect.height, 10f, $"{line.name}: room for a line of text.");
                Assert.GreaterOrEqual(line.offsetMin.y, 0f, $"{line.name}: inside the row, not under it.");
            }

            Assert.IsNotEmpty(row.StateText);
            Assert.IsNotEmpty(row.QueueText);
        }

        [UnityTest]
        public IEnumerator NoOverloadWarningBeforeTheIslandShowsTheQueue()
        {
            // Food 20 on the empty Restaurant turns into a bottleneck. The asset is restored afterwards.
            int savedFood = Game.Config.waves[0].food;
            Game.Config.waves[0].food = 20;
            try
            {
                BuildingView restaurant = _island.GetView(BuildingId.Restaurant);
                NeedRowView food = _ui.Needs.Rows[2];
                Game.StartWave();
                Game.Tick(Game.Config.wave.incomingDuration);
                bool sawWarning = false;
                while (Game.Phase == GamePhase.WaveActive && Game.WaveTime < 200)
                {
                    PlayInLockstep(0.25);
                    yield return null;
                    bool warned = food.StateText == GameText.NeedStateLabel(NeedState.Bottleneck, false);
                    if (restaurant.ShownWaiting <= Game.Config.wave.bottleneckThreshold)
                    {
                        Assert.IsFalse(warned, $"{Game.WaveTime:0.0} s: \"Queue growing!\" with only {restaurant.ShownWaiting} in line on the island.");
                        Assert.AreNotEqual(NeedState.Bottleneck, restaurant.ShownState, "No red glow without a queue.");
                        Assert.IsFalse(_ui.SpeedUps.IsButtonVisible(BuildingId.Restaurant), "No Speed Up without a queue.");
                    }

                    sawWarning |= warned;
                }

                Assert.IsTrue(sawWarning, "Once the queue is there, the warning shows.");
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
            }
        }

        [UnityTest]
        public IEnumerator OUR37_TheHeaderSaysWhenAllGuestsHaveArrived()
        {
            PauseService();
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 30);
            yield return null;
            Assert.AreEqual("Guests arriving...", _ui.Needs.ArrivalsText);

            Game.Tick(Game.Config.wave.waveTimer);
            yield return null;
            Assert.AreEqual("All guests arrived", _ui.Needs.ArrivalsText);
        }

        [UnityTest]
        public IEnumerator OUR37_TappingARowOpensWorkerAllocationForItsBuilding()
        {
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 1);
            yield return null;

            _ui.Needs.Rows[2].Button.onClick.Invoke();
            yield return null;

            Assert.IsTrue(_ui.Workers.IsOpen);
            Assert.AreEqual(BuildingId.Restaurant, _ui.Workers.Building);
        }

        [UnityTest]
        public IEnumerator OUR37_ThePanelIsHiddenAfterTheWaveAndShowsTheFinalCounts()
        {
            GuestCrowdView guests = _island.Guests;

            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer + 60);
            yield return null;

            Assert.AreEqual(GamePhase.WaveResolving, Game.Phase, "Everyone is served.");

            // The panel counts a guest once it has walked out of its building: let them finish their visits.
            for (int i = 0; i < 4000 && (guests.GetShownServed(NeedId.Rooms) < 8 || guests.GetShownServed(NeedId.Food) < 6); i++)
            {
                guests.FastForward(0.05f);
            }

            yield return null;
            Assert.AreEqual(GamePhase.WaveResolving, Game.Phase, "The guests are still on their way to the boat.");
            Assert.IsTrue(_ui.Needs.IsVisible, "The final counts stay up while the guests leave.");
            Assert.AreEqual("Rooms  8/8", _ui.Needs.Rows[0].ProgressText);
            Assert.AreEqual("Food  6/6", _ui.Needs.Rows[2].ProgressText);
            Assert.AreEqual("All served", _ui.Needs.Rows[2].StateText);
            AssertRowColor(_ui.Needs.Rows[2], GreyboxPalette.NeedGood);

            guests.FastForward(180f);
            yield return null;
            yield return null;

            Assert.AreEqual(GamePhase.WaveComplete, Game.Phase);
            Assert.IsFalse(_ui.Needs.IsVisible);
        }

        [UnityTest]
        public IEnumerator OUR35_WhenEveryoneIsServedTheGuestsBoardAndTheWaveEnds()
        {
            GuestCrowdView guests = _island.Guests;

            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer);
            yield return null;
            guests.FastForward(60f);

            // Some guests are still being served (12 s / 36 s per guest); finish them directly.
            foreach (NeedId need in new[] { NeedId.Rooms, NeedId.Drinks, NeedId.Food })
            {
                while (Game.CurrentWave.FinishService(need)) { }
            }

            Game.Tick(0.1);
            Assert.AreEqual(GamePhase.WaveResolving, Game.Phase, "Everyone is served.");
            yield return null;
            Assert.AreEqual(GamePhase.WaveResolving, Game.Phase, "The guests are still on the island.");
            Assert.IsFalse(guests.AllBoarded);
            Assert.AreEqual("WAVE 1: GUESTS LEAVING", _ui.Hud.StatusText);

            guests.FastForward(120f);
            yield return null;
            yield return null;

            Assert.IsTrue(guests.AllBoarded, "Every guest made its visits and walked back to the boat.");
            Assert.AreEqual(GamePhase.WaveComplete, Game.Phase);
            Assert.AreEqual(1, Game.CompletedWaves);
            Assert.AreEqual("WAVE 1 COMPLETE", _ui.Hud.StatusText);
            foreach (NeedId need in new[] { NeedId.Rooms, NeedId.Drinks, NeedId.Food })
            {
                Assert.AreEqual(guests.Plan.CountVisits(need), guests.GetDeliveredCount(need), $"Every {need} visit was made.");
            }
        }

        [UnityTest]
        public IEnumerator OUR38_OUR39_AnOverloadedBuildingGlowsRedThenGreenWhenAWorkerHelps()
        {
            // Build doc numbers: 12 s per guest, Food 20 on the empty Restaurant. The asset is restored afterwards.
            Game.Config.wave.serviceTime = 12f;
            int savedFood = Game.Config.waves[0].food;
            Game.Config.waves[0].food = 20;
            try
            {
                BuildingView restaurant = _island.GetView(BuildingId.Restaurant);
                Game.StartWave();
                Game.Tick(Game.Config.wave.incomingDuration);
                // The warning comes with the queue on the island: play in step with the walking guests until it shows.
                while (Game.WaveTime < 60 || (_island.GetView(BuildingId.Restaurant).ShownState != NeedState.Bottleneck && Game.WaveTime < 150))
                {
                    PlayInLockstep(0.05);
                }

                yield return null;
                yield return null;

                Assert.AreEqual(NeedState.Bottleneck, Game.GetBuildingState(BuildingId.Restaurant));
                Assert.AreEqual(NeedState.Bottleneck, restaurant.ShownState);
                Assert.IsTrue(restaurant.ShowsStateGlow, "Red glow around the Restaurant.");
                Assert.IsFalse(_island.GetView(BuildingId.Reception).ShowsStateGlow, "The Reception keeps up.");
                Assert.IsTrue(_ui.StateToast.IsVisible);
                Assert.AreEqual("! Restaurant queue growing", _ui.StateToast.Title);
                Assert.AreEqual("\"Food takes a bit too long.\"", _ui.StateToast.Quote);
                Assert.LessOrEqual(Corners(_ui.StateToast.Panel)[2].x, Corners(_ui.Hud.CoinsPill)[0].x, "The toast never runs under the Coins pill.");

                Game.MoveWorker(BuildingId.Reception, BuildingId.Restaurant);
                yield return null;

                Assert.AreEqual(NeedState.Recovering, restaurant.ShownState, "Catching up in the same moment as the move.");
                Assert.IsTrue(restaurant.ShowsStateGlow, "Green glow: still busy, but getting better.");
                Assert.AreEqual("Restaurant is catching up", _ui.StateToast.Title);
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
            }
        }

        /// <summary>
        /// The whole of wave 1 with the shipped config and the starting Workers, in 0.05 s steps with the guests
        /// walking in lockstep: when the last guest arrives, when the last one is served, and when the last one is
        /// back on the boat (the wave end). Logs the timeline as "[Wave 1 timeline] ...".
        /// </summary>
        [UnityTest]
        public IEnumerator Wave1Timeline_ArrivalsServiceAndBoarding()
        {
            const float step = 0.05f;
            GuestCrowdView guests = _island.Guests;
            NeedId[] needs = { NeedId.Rooms, NeedId.Drinks, NeedId.Food };
            double staffed = Game.GetServiceSeconds(BuildingId.Reception);
            double empty = Game.GetServiceSeconds(BuildingId.Restaurant);

            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration);
            Assert.AreEqual(GamePhase.WaveActive, Game.Phase);

            double time = 0, lastArrival = 0, lastStepOff = 0, allServed = -1, lastBoarded = -1;
            int arrived = 0, steppedOff = 0;
            while (time < 900 && Game.Phase != GamePhase.WaveComplete)
            {
                Game.Tick(step);
                guests.FastForward(step);
                _island.Refresh();
                time += step;

                int nowArrived = needs.Sum(n => Game.GetNeedStatus(n).Arrived);
                if (nowArrived > arrived) { arrived = nowArrived; lastArrival = time; }
                if (guests.SpawnedCount > steppedOff) { steppedOff = guests.SpawnedCount; lastStepOff = time; }
                if (allServed < 0 && Game.Phase == GamePhase.WaveResolving) allServed = Game.LastWaveResult.Duration;
                if (Game.Phase == GamePhase.WaveComplete) lastBoarded = time;
            }

            Debug.Log($"[Wave 1 timeline] service with a Worker {staffed:0.##} s, without {empty:0.##} s; " +
                      $"last unit arrives {lastArrival:0.##} s ({arrived} units); last guest steps off the boat {lastStepOff:0.##} s ({steppedOff} guests); " +
                      $"everyone served {allServed:0.##} s; last guest back on the boat (wave end) {lastBoarded:0.##} s");
            yield return null;

            Assert.AreEqual(12, staffed, 1e-4, "Build doc: 12 s per guest with a Worker.");
            Assert.AreEqual(12 / 0.33, empty, 1e-4, "Build doc: 12 / 0.33 = 36.4 s without.");
            Assert.AreEqual(22, arrived);
            Assert.AreEqual(90, lastArrival, step + 1e-6, "Guests stop arriving at 90 s (wave_timer).");
            Assert.AreEqual(90 + empty, allServed, 0.1, "The last Food guest (90 s) on the empty Restaurant is done 36.4 s later.");
            Assert.AreEqual(GamePhase.WaveComplete, Game.Phase, "The wave ends once the last guest has boarded.");
            Assert.Greater(lastBoarded, allServed, "Guests still walk back to the boat after the last service.");
            Assert.Less(lastBoarded, allServed + 10, "Once everyone is served the guests only walk back: WAVE_RESOLVING is short (OUR-35).");
        }

        /// <summary>Plays the wave that was just started until every guest is back on the boat.</summary>
        private IEnumerator FinishStartedWave()
        {
            Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer + 120); // wave 2's Food queue on the empty Restaurant needs about 65 s after the arrivals
            yield return null;
            Assert.AreEqual(GamePhase.WaveResolving, Game.Phase, "Everyone is served.");

            _island.Guests.FastForward(300f);
            yield return null;
            yield return null;
            Assert.AreEqual(GamePhase.WaveComplete, Game.Phase, "Every guest is back on the boat.");
        }

        [UnityTest]
        public IEnumerator OUR40_TheOverlayAppearsOnlyOnceTheWaveIsComplete()
        {
            TurnOffSlowService();
            yield return null;
            Assert.IsFalse(_ui.WaveComplete.IsVisible, "Not before the wave.");

            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 1);
            yield return null;
            Assert.AreEqual(GamePhase.WaveActive, Game.Phase);
            Assert.IsFalse(_ui.WaveComplete.IsVisible, "Never as a pop-up during the wave.");

            yield return FinishStartedWave();

            Assert.IsTrue(_ui.WaveComplete.IsVisible);
            Assert.AreEqual("WAVE 1 COMPLETE", _ui.WaveComplete.TitleText);
            Assert.AreEqual(string.Empty, _ui.WaveComplete.MessageText, "The PERFORMANCE part replaces the message.");
            Assert.IsTrue(_ui.WaveComplete.PerformanceVisible);
            Assert.AreEqual("12/12", _ui.WaveComplete.StatText);
            Assert.AreEqual(GreyboxPalette.NeedGood, _ui.WaveComplete.GuestsServedColor, "Everyone is served: green.");
            Assert.AreEqual(GreyboxPalette.NeedGood, _ui.WaveComplete.SatisfactionColor, "Perfect: green.");
            Assert.AreEqual("Rooms, Drinks & Food went great!", _ui.WaveComplete.WentGreatText);
            Assert.AreEqual(string.Empty, _ui.WaveComplete.NeedsWorkerText, "Only the lines that apply.");
            Assert.AreEqual(string.Empty, _ui.WaveComplete.NeedsCapacityText);
            Assert.AreEqual(string.Empty, _ui.WaveComplete.NextUpgradeText, "OUR-30: no building was overloaded.");
            Assert.IsTrue(_ui.WaveComplete.StarsVisible);
            Assert.AreEqual(5, _ui.WaveComplete.EarnedStars, "Nobody was delayed in wave 1: Perfect shows all five stars.");
            Assert.IsTrue(_ui.WaveComplete.PerfectVisible, "PERFECT! tells Perfect apart from five stars.");
            Assert.AreEqual("100%", _ui.WaveComplete.SatisfactionText);
            Assert.IsFalse(_ui.Hud.StartWaveButton.gameObject.activeInHierarchy, "Continue is the only main button.");
        }

        [UnityTest]
        public IEnumerator WaveEvaluation_SlowServiceWithoutAQueueStaysPerfect()
        {
            Game.StartWave();
            yield return FinishStartedWave();

            // Build doc §4.4 / AC1b: only the wait for a seat counts, never the service time. The Restaurant has no
            // Worker and serves slowly, but in wave 1 nobody has to queue for a seat there.
            WaveResult result = Game.LastWaveResult;
            Assert.AreEqual(WaveRating.Perfect, result.Rating, "Nobody waited for a seat.");
            Assert.IsTrue(_island.Guests.TryGetShownSatisfaction(out double shown));
            Assert.AreEqual(result.Satisfaction, shown, 1e-6, "The live bar ends on the Wave Complete result.");
            Assert.IsTrue(_ui.WaveComplete.PerfectVisible);
            Assert.AreEqual(string.Empty, _ui.WaveComplete.NeedsWorkerText, "No \"needs a Worker\" without a queue.");
            Assert.AreEqual(string.Empty, _ui.WaveComplete.NeedsCapacityText);
        }

        [UnityTest]
        public IEnumerator WaveEvaluation_ALongQueueShowsALowerRatingAndSatisfaction()
        {
            int savedFood = Game.Config.waves[0].food;
            Game.Config.waves[0].food = 30; // a big Food demand on the empty Restaurant
            try
            {
                Game.StartWave();
                Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer + 600);
                yield return null;
                _island.Guests.FastForward(600f);
                yield return null;
                yield return null;
                Assert.AreEqual(GamePhase.WaveComplete, Game.Phase);

                WaveResult result = Game.LastWaveResult;
                Assert.Less(result.Rating, WaveRating.ThreeStars);
                Assert.IsTrue(_ui.WaveComplete.IsVisible);
                Assert.AreEqual($"{(int)System.Math.Floor(result.Satisfaction + 1e-6)}%", _ui.WaveComplete.SatisfactionText);
                Assert.AreEqual((int)result.Rating, _ui.WaveComplete.EarnedStars, "One gold star per tier reached, the rest grey.");
                Assert.IsFalse(_ui.WaveComplete.PerfectVisible);
                Assert.AreEqual("WAVE 1 COMPLETE", _ui.WaveComplete.TitleText, "Calm tone: the wave still completes.");
                Assert.AreEqual("Next upgrade: more seats at the Restaurant", _ui.WaveComplete.NextUpgradeText, "OUR-30: the longest bottleneck.");
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
            }
        }

        /// <summary>OUR-51: plays wave 1 with a big Food demand on the empty Restaurant (its queue needs minutes) to Wave Complete.</summary>
        private IEnumerator FinishAWaveWithALongFoodQueue()
        {
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer + 600);
            yield return null;
            _island.Guests.FastForward(600f);
            yield return null;
            yield return null;
            Assert.AreEqual(GamePhase.WaveComplete, Game.Phase);
        }

        [UnityTest]
        public IEnumerator OUR51_AfterContinueTheCardSuggestsTheWorstBuildingAndLaterClosesIt()
        {
            int savedFood = Game.Config.waves[0].food;
            Game.Config.waves[0].food = 30; // a big Food demand on the empty Restaurant
            try
            {
                yield return FinishAWaveWithALongFoodQueue();
                Assert.IsFalse(_ui.UpgradeSuggestion.IsVisible, "Wave Complete comes first.");

                _ui.WaveComplete.ContinueButton.onClick.Invoke();
                yield return null;

                Assert.IsTrue(_ui.UpgradeSuggestion.IsVisible, "S5 follows Wave Complete.");
                Assert.AreEqual("Upgrade the Restaurant", _ui.UpgradeSuggestion.TitleText);
                Assert.AreEqual(
                    GameText.UpgradeSuggestionReason(Game, NeedId.Food, Game.LastWaveResult.Breakdown.UpgradeBottleneckSeconds),
                    _ui.UpgradeSuggestion.ReasonText);
                Assert.AreEqual("3 seats", _ui.UpgradeSuggestion.SeatsBeforeText, "OUR-52: before");
                Assert.AreEqual("5 seats", _ui.UpgradeSuggestion.SeatsAfterText, "OUR-52: after the upgrade");
                Assert.AreEqual(GreyboxPalette.NeedGood, _ui.UpgradeSuggestion.SeatsAfterColor);
                Assert.AreEqual("+2 guests served at the same time.", _ui.UpgradeSuggestion.BenefitText);

                _ui.UpgradeSuggestion.LaterButton.onClick.Invoke();
                yield return null;

                Assert.IsFalse(_ui.UpgradeSuggestion.IsVisible);
                Assert.IsNull(Game.UpgradeSuggestion);
                Assert.IsTrue(_ui.Hud.StartWaveButton.gameObject.activeInHierarchy, "Back to the island for the next wave.");
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
            }
        }

        [UnityTest]
        public IEnumerator OUR53_UpgradeNowUpgradesTheBuildingForItsCoins()
        {
            int savedFood = Game.Config.waves[0].food;
            Game.Config.waves[0].food = 30;
            try
            {
                NewGameWithCoins(1000);
                yield return FinishAWaveWithALongFoodQueue();
                _ui.WaveComplete.ContinueButton.onClick.Invoke();
                yield return null;
                Assert.IsTrue(_ui.UpgradeSuggestion.IsVisible);
                int coins = Game.Coins; // the 1,000 plus what wave 1 paid on CLAIM REWARDS

                Assert.AreEqual("Cost: 500 Coins", _ui.UpgradeSuggestion.CostText, "The Build doc price (upgrade_cost).");
                Assert.IsTrue(_ui.UpgradeSuggestion.UpgradeNowButton.interactable);

                _ui.UpgradeSuggestion.UpgradeNowButton.onClick.Invoke();
                yield return null;

                Assert.IsFalse(_ui.UpgradeSuggestion.IsVisible);
                Assert.AreEqual(coins - 500, Game.Coins, "The same price as in the Shop.");
                Assert.AreEqual(2, Game.GetBuilding(BuildingId.Restaurant).Level);
                Assert.AreEqual(5, _island.GetView(BuildingId.Restaurant).ShownSeats, "The island shows the new seats at once.");
                Assert.IsTrue(_ui.StateToast.IsVisible);
                Assert.AreEqual("Restaurant: 5 seats now!", _ui.StateToast.Title);
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
            }
        }

        [UnityTest]
        public IEnumerator OUR53_ShortOfCoinsTheSuggestionSaysWhatIsMissingAndLaterStillWorks()
        {
            int savedFood = Game.Config.waves[0].food;
            int savedCost = Game.Config.GetBuilding(BuildingId.Restaurant).levels[1].upgradeCost;
            Game.Config.waves[0].food = 30;
            Game.Config.GetBuilding(BuildingId.Restaurant).levels[1].upgradeCost = 100_000; // more than any wave pays
            try
            {
                yield return FinishAWaveWithALongFoodQueue();
                _ui.WaveComplete.ContinueButton.onClick.Invoke();
                yield return null;
                Assert.IsTrue(_ui.UpgradeSuggestion.IsVisible, "Shown anyway: the player sees what they are saving for.");

                Assert.AreEqual(GameText.UpgradeCost(100_000, Game.Coins), _ui.UpgradeSuggestion.CostText);
                StringAssert.Contains("Missing: ", _ui.UpgradeSuggestion.CostText);
                Assert.IsFalse(_ui.UpgradeSuggestion.UpgradeNowButton.interactable, "Greyed, not hidden.");

                _ui.UpgradeSuggestion.UpgradeNowButton.onClick.Invoke(); // a greyed button can't be tapped; even if it were
                yield return null;
                Assert.AreEqual(1, Game.GetBuilding(BuildingId.Restaurant).Level, "Nothing was bought.");
                Assert.IsTrue(_ui.UpgradeSuggestion.IsVisible, "The card stays until LATER.");

                _ui.UpgradeSuggestion.LaterButton.onClick.Invoke();
                yield return null;
                Assert.IsFalse(_ui.UpgradeSuggestion.IsVisible);
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
                Game.Config.GetBuilding(BuildingId.Restaurant).levels[1].upgradeCost = savedCost;
            }
        }

        [UnityTest]
        public IEnumerator OUR30_ABuildingAtItsLastLevelIsNotTheNextUpgrade()
        {
            int savedFood = Game.Config.waves[0].food;
            Game.Config.waves[0].food = 30;
            try
            {
                NewGameWithCoins(1700); // both upgrades: 500 + 1,200
                Assert.AreEqual(UpgradeResult.Upgraded, Game.UpgradeBuilding(BuildingId.Restaurant));
                Assert.AreEqual(UpgradeResult.Upgraded, Game.UpgradeBuilding(BuildingId.Restaurant));
                yield return FinishAWaveWithALongFoodQueue();
                Assert.AreEqual(NeedId.Food, Game.LastWaveResult.Breakdown.UpgradeNeed, "The Restaurant's queue was still too long.");

                Assert.AreEqual(string.Empty, _ui.WaveComplete.NextUpgradeText, "7 seats is the last level: nothing to upgrade.");
                _ui.WaveComplete.ContinueButton.onClick.Invoke();
                yield return null;
                Assert.IsFalse(_ui.UpgradeSuggestion.IsVisible);
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
            }
        }

        [UnityTest]
        public IEnumerator Coins_TheTopBarShowsThemAndClaimRewardsAddsWhatTheWavePaid()
        {
            yield return null;
            int start = Game.Coins;
            Assert.AreEqual(Game.Config.coins.startingCoins, start);
            Assert.AreEqual(GameText.Coins(start), _ui.Hud.CoinsText);
            Assert.IsTrue(_ui.Hud.CoinsPill.gameObject.activeInHierarchy, "Coins sit in the top bar, left of Energy.");
            Assert.Less(_ui.Hud.CoinsPill.anchoredPosition.x, _ui.Hud.EnergyPill.anchoredPosition.x);
            Assert.LessOrEqual(Corners(_ui.Hud.StatusPill)[2].x, Corners(_ui.Hud.CoinsPill)[0].x, "The status pill ends before the Coins pill.");

            Game.StartWave();
            yield return FinishStartedWave();

            WaveResult result = Game.LastWaveResult;
            int gain = Game.Config.coins.GetGain(result.UnitsServed, result.Rating);
            Assert.Greater(gain, 0);
            Assert.AreEqual(gain, result.CoinsGain);
            Assert.AreEqual($"+{GameText.Coins(gain)}", _ui.WaveComplete.CoinsGainText);
            Assert.AreEqual(GameText.Coins(start), _ui.Hud.CoinsText, "Shown on the card, added by Claim Rewards.");

            _ui.WaveComplete.ContinueButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GameText.Coins(start + gain), _ui.Hud.CoinsText, "Claimed.");
            Assert.AreEqual(string.Empty, _ui.WaveComplete.CoinsGainText, "The rewards leave with the card.");
        }

        [UnityTest]
        public IEnumerator ResortValue_TheTopBarShowsItAndWaveCompleteShowsWhatTheWaveAdded()
        {
            yield return null;
            int start = Game.ResortValue;
            Assert.AreEqual(Game.Config.resortValue.startingValue, start);
            Assert.AreEqual(GameText.ResortValue(start), _ui.Hud.ResortValueText);

            Game.StartWave();
            yield return FinishStartedWave();

            WaveResult result = Game.LastWaveResult;
            int gain = Game.Config.resortValue.GetGain(result.Rating);
            Assert.Greater(gain, 0, "Wave 1 handled with the starting Workers earns Resort Value.");
            Assert.AreEqual(gain, result.ResortValueGain);
            Assert.AreEqual($"+{GameText.ResortValue(gain)}", _ui.WaveComplete.ResortValueGainText);
            Assert.AreEqual(GameText.ResortValue(start), _ui.Hud.ResortValueText, "Shown on the card, added by Claim Rewards.");

            _ui.WaveComplete.ContinueButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GameText.ResortValue(start + gain), _ui.Hud.ResortValueText, "Claimed.");
        }

        [UnityTest]
        public IEnumerator ResortValue_AWeakWaveShowsPlusZeroAndTheTopBarStaysTheSame()
        {
            int savedFood = Game.Config.waves[0].food;
            Game.Config.waves[0].food = 30; // a big Food demand on the empty Restaurant
            try
            {
                yield return null;
                int start = Game.ResortValue;

                Game.StartWave();
                Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer + 600);
                yield return null;
                _island.Guests.FastForward(600f);
                yield return null;
                yield return null;
                Assert.AreEqual(GamePhase.WaveComplete, Game.Phase);

                Assert.Less(Game.LastWaveResult.Rating, WaveRating.ThreeStars);
                Assert.AreEqual("+0", _ui.WaveComplete.ResortValueGainText);
                Assert.AreEqual(start, Game.ResortValue, "Resort Value never drops.");
                Assert.AreEqual(GameText.ResortValue(start), _ui.Hud.ResortValueText);
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
            }
        }

        private static Vector3[] Corners(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return corners;
        }

        [UnityTest]
        public IEnumerator ResortValue_SitsInTheTopBarLeftOfTheGear()
        {
            yield return null;

            Assert.IsTrue(_ui.Hud.ResortValuePill.gameObject.activeInHierarchy);
            var pill = new Vector3[4];
            var gear = new Vector3[4];
            _ui.Hud.ResortValuePill.GetWorldCorners(pill);
            ((RectTransform)_ui.Settings.GearButton.transform).GetWorldCorners(gear);
            Assert.Greater(pill[2].y, Screen.height * 0.9f, "In the top bar.");
            Assert.LessOrEqual(pill[2].x, gear[0].x, "Left of the gear, not on top of it.");
        }

        [UnityTest]
        public IEnumerator OUR29_ClaimRewardsAddsTheWholeRewardToTheTopBarInOneTap()
        {
            yield return null;
            int coins = Game.Coins, energy = Game.Energy, resortValue = Game.ResortValue;
            Game.StartWave();
            yield return FinishStartedWave();

            Button claim = _ui.WaveComplete.ContinueButton;
            Assert.AreEqual(GameText.ClaimRewardsLabel, claim.GetComponentInChildren<TMPro.TMP_Text>().text);
            Assert.AreEqual("CLAIM REWARDS", GameText.ClaimRewardsLabel, "UI doc S4's main button.");
            Assert.AreEqual(GameText.Coins(coins), _ui.Hud.CoinsText, "Nothing is added before the tap.");
            Assert.AreEqual(GameText.Energy(energy), _ui.Hud.EnergyText);
            Assert.AreEqual(GameText.ResortValue(resortValue), _ui.Hud.ResortValueText);

            WaveResult result = Game.LastWaveResult;
            claim.onClick.Invoke();
            yield return null;

            Assert.AreEqual(GamePhase.AwaitingWave, Game.Phase);
            Assert.IsFalse(_ui.WaveComplete.IsVisible);
            Assert.AreEqual(GameText.Coins(coins + result.CoinsGain), _ui.Hud.CoinsText);
            Assert.AreEqual(GameText.Energy(energy + result.TotalEnergyGain), _ui.Hud.EnergyText);
            Assert.AreEqual(GameText.ResortValue(resortValue + result.TotalResortValueGain), _ui.Hud.ResortValueText);
        }

        [UnityTest]
        public IEnumerator OUR40_ContinueReturnsToTheIslandWithTheNextForecast()
        {
            Game.StartWave();
            yield return FinishStartedWave();

            _ui.WaveComplete.ContinueButton.onClick.Invoke();
            yield return null;

            Assert.AreEqual(GamePhase.AwaitingWave, Game.Phase);
            Assert.IsFalse(_ui.WaveComplete.IsVisible);
            Assert.AreEqual("READY FOR GUESTS", _ui.Hud.StatusText);
            Assert.IsTrue(_ui.Hud.ForecastVisible);
            Assert.AreEqual(2, Game.GetNextWaveForecast().WaveNumber);
            Assert.IsTrue(_ui.Hud.StartWaveButton.gameObject.activeInHierarchy, "Welcome Guests is back.");
            StringAssert.Contains("Wave 2", _ui.Hud.StartWaveButton.GetComponentInChildren<TMPro.TMP_Text>().text);
        }

        [UnityTest]
        public IEnumerator OUR40_TheNextWaveEndsWithItsOwnNumber()
        {
            Game.StartWave();
            yield return FinishStartedWave();
            _ui.WaveComplete.ContinueButton.onClick.Invoke();
            yield return null;

            _ui.Hud.StartWaveButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GamePhase.WaveIncoming, Game.Phase);
            Assert.AreEqual(2, Game.CurrentWave.WaveNumber);

            yield return FinishStartedWave();

            Assert.IsTrue(_ui.WaveComplete.IsVisible);
            Assert.AreEqual("WAVE 2 COMPLETE", _ui.WaveComplete.TitleText);
            Assert.AreEqual("18/18", _ui.WaveComplete.StatText);
            Assert.AreEqual(2, Game.LastWaveResult.WaveNumber, "The card shows wave 2's own evaluation.");
            Assert.Less(Game.LastWaveResult.Rating, WaveRating.Perfect, "Wave 2 left alone: a Food queue and a slow Restaurant without a Worker.");
            Assert.AreEqual((int)Game.LastWaveResult.Rating, _ui.WaveComplete.EarnedStars);
            Assert.IsFalse(_ui.WaveComplete.PerfectVisible, "Without PERFECT! it is not a Perfect wave.");
            Assert.AreEqual($"{(int)System.Math.Floor(Game.LastWaveResult.Satisfaction + 1e-6)}%", _ui.WaveComplete.SatisfactionText);
        }

        [UnityTest]
        public IEnumerator OUR45_ABuildingThatIsCatchingUpIsNotCalledTooSmall()
        {
            int savedFood = Game.Config.waves[0].food;
            Game.Config.waves[0].food = 20;
            try
            {
                Game.StartWave();
                Game.Tick(Game.Config.wave.incomingDuration);
                for (int i = 0; i < 60; i++) Game.Tick(1);
                Game.MoveWorker(BuildingId.Reception, BuildingId.Restaurant);
                Assert.AreEqual(NeedState.Recovering, Game.GetNeedState(NeedId.Food));
                Assert.Greater(Game.GetNeedStatus(NeedId.Food).Waiting, Game.Config.wave.bottleneckThreshold);

                _ui.OpenWorkerAllocation(BuildingId.Restaurant);
                yield return null;

                StringAssert.DoesNotContain("too small", _ui.Workers.SubtitleText);
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
            }
        }

        [UnityTest]
        public IEnumerator OUR45_ABuildingWhoseQueueStillGrowsWithAWorkerIsCalledTooSmall()
        {
            int savedFood = Game.Config.waves[0].food;
            Game.Config.waves[0].food = 40;
            try
            {
                Game.MoveWorker(BuildingId.Reception, BuildingId.Restaurant);
                Game.StartWave();
                Game.Tick(Game.Config.wave.incomingDuration);
                for (int i = 0; i < 60; i++) Game.Tick(1);
                Assert.AreEqual(NeedState.Bottleneck, Game.GetNeedState(NeedId.Food));

                _ui.OpenWorkerAllocation(BuildingId.Restaurant);
                yield return null;

                StringAssert.Contains("too small", _ui.Workers.SubtitleText);
            }
            finally
            {
                Game.Config.waves[0].food = savedFood;
            }
        }

        [UnityTest]
        public IEnumerator OUR45_TheSheetKeepsItsNumbersCurrentWhileOpen()
        {
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration + 20);
            _ui.OpenWorkerAllocation(BuildingId.Restaurant);
            yield return null;
            string before = _ui.Workers.Options[0].GetComponentInChildren<TMPro.TMP_Text>().text;

            Game.Tick(30);
            yield return null;

            NeedStatus rooms = Game.GetNeedStatus(NeedId.Rooms);
            NeedStatus food = Game.GetNeedStatus(NeedId.Food);
            string after = _ui.Workers.Options[0].GetComponentInChildren<TMPro.TMP_Text>().text;
            Assert.AreNotEqual(before, after, "The numbers moved on while the sheet was open.");
            StringAssert.Contains($"Rooms: {rooms.Served}/{rooms.Total} served, {rooms.Waiting} waiting", after);
            StringAssert.Contains($"Food: {food.Served}/{food.Total} served, {food.Waiting} waiting", _ui.Workers.SubtitleText);
        }

        [UnityTest]
        public IEnumerator AtTheEndOfTheWaveTheGuestsInsideDoNotAllRushOutAtOnce()
        {
            GuestCrowdView guests = _island.Guests;
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration);
            while (Game.Phase == GamePhase.WaveActive && Game.WaveTime < 300) PlayInLockstep(0.05);
            Assert.AreEqual(GamePhase.WaveResolving, Game.Phase, "The Core has served everyone.");

            int inside = guests.InsideCount;
            Assume.That(inside, Is.GreaterThanOrEqualTo(1), "Someone walked in shortly before the last service.");
            guests.FastForward(0.5f);
            yield return null;
            Assert.Greater(guests.InsideCount, 0, "The guests still inside sit out their service time instead of all leaving at once.");
        }

        [UnityTest]
        public IEnumerator OUR35_InEveryWaveTheGuestsLeaveWithinAServiceTimeOfTheLastService()
        {
            const float step = 0.05f;
            GuestCrowdView guests = _island.Guests;
            for (int wave = 0; wave < Game.Config.waves.Count; wave++)
            {
                Game.StartWave();
                Game.Tick(Game.Config.wave.incomingDuration);
                double resolving = 0;
                while (Game.Phase != GamePhase.WaveComplete && resolving < 60)
                {
                    Game.Tick(step);
                    guests.FastForward(step);
                    _island.Refresh();
                    if (Game.Phase != GamePhase.WaveActive) resolving += step;
                }

                // Every guest sits out its service time, also at the end: the slowest (no Worker) takes the longest.
                double longest = Game.Config.wave.GetServiceSeconds(false);
                Assert.Less(resolving, longest + 8, $"Wave {wave + 1}: once everyone is served, the last guests finish their visit and walk back (OUR-35).");
                Game.ContinueAfterWave();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AfterTheLastWaveTheDimmedCardOffersPlayAgain()
        {
            ResortGame finishedGame = Game;
            int waves = Game.Config.waves.Count;
            for (int wave = 0; wave < waves; wave++)
            {
                Game.StartWave();
                Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer + 600);
                yield return null;
                _island.Guests.FastForward(300f);
                yield return null;
                yield return null;
                Assert.AreEqual(GamePhase.WaveComplete, Game.Phase, $"Wave {wave + 1} is complete.");
                _ui.WaveComplete.ContinueButton.onClick.Invoke();
                yield return null;
            }

            Assert.IsFalse(Game.HasNextWave);
            Assert.IsTrue(_ui.WaveComplete.IsVisible, "The dimmed card stays up after the last wave.");
            Assert.AreEqual("ALL WAVES PLAYED", _ui.WaveComplete.TitleText);
            Assert.AreEqual($"{waves}/{waves}", _ui.WaveComplete.StatText);
            Assert.IsFalse(_ui.WaveComplete.StarsVisible, "No single wave's rating after the last wave.");
            Assert.IsFalse(_ui.WaveComplete.PerfectVisible);
            Assert.AreEqual(string.Empty, _ui.WaveComplete.SatisfactionText);
            Assert.AreEqual("Every wave of guests had a great stay!", _ui.WaveComplete.MessageText);
            Assert.IsFalse(_ui.WaveComplete.PerformanceVisible);
            Assert.AreEqual(string.Empty, _ui.WaveComplete.WentGreatText, "No single wave's breakdown after the last wave.");
            StringAssert.Contains("PLAY AGAIN", _ui.WaveComplete.ContinueButton.GetComponentInChildren<TMPro.TMP_Text>().text);

            _ui.WaveComplete.ContinueButton.onClick.Invoke();
            yield return null;

            Assert.AreNotSame(finishedGame, Game, "Play Again starts a new game.");
            Assert.AreEqual(GamePhase.AwaitingWave, Game.Phase);
            Assert.AreEqual(1, Game.GetNextWaveForecast().WaveNumber);
            Assert.IsFalse(_ui.WaveComplete.IsVisible);
            Assert.IsTrue(_ui.Hud.StartWaveButton.gameObject.activeInHierarchy, "Welcome Guests is back.");
            Assert.IsFalse(Game.GetBuilding(BuildingId.Restaurant).HasWorker, "Workers start where the config puts them.");
        }

        /// <summary>Starts wave 1 with a Sudden rush (as wave 2 would have) and plays it to just after 45 s.</summary>
        private IEnumerator StartWaveWithSuddenRush()
        {
            Game.Config.wave.suddenRushEnabled = true;
            Game.Config.wave.suddenRushWave = 1;
            Game.StartWave();
            Game.Tick(Game.Config.wave.incomingDuration);
            for (int i = 0; i < 46; i++) Game.Tick(1);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SuddenRush_ThePanelAsksToMoveAWorkerToTheBuildingWithoutOne()
        {
            yield return StartWaveWithSuddenRush();

            SuddenRush rush = Game.CurrentWave.SuddenRush;
            Assert.IsNotNull(rush);
            Assert.AreEqual(BuildingId.Restaurant, rush.Building, "The Restaurant has no Worker.");
            Assert.AreEqual(12, Game.GetNeedStatus(NeedId.Food).Total, "Food 6 + 6 extra guests.");
            Assert.AreEqual(GamePhase.WaveActive, Game.Phase, "The wave doesn't pause.");

            SuddenRushPromptView prompt = _ui.SuddenRush;
            Assert.IsTrue(prompt.IsVisible);
            Assert.AreEqual("Sudden rush at Restaurant!", prompt.Title);
            Assert.AreEqual("+6 guests want Food, and the Restaurant has no Worker.", prompt.Detail);

            prompt.MoveWorkerButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(_ui.Workers.IsOpen, "Move Worker here opens Worker Allocation for the Restaurant.");

            Assert.AreEqual(WorkerMoveResult.Moved, Game.MoveWorker(BuildingId.Reception, BuildingId.Restaurant));
            yield return null;
            Assert.IsFalse(prompt.IsVisible, "A Worker is there now: the prompt goes away.");
        }

        [UnityTest]
        public IEnumerator SuddenRush_TheCardNeverCoversANeedRow()
        {
            yield return StartWaveWithSuddenRush();
            yield return null; // the rows make room in the frame the card appears

            Assert.IsTrue(_ui.SuddenRush.IsVisible);
            var corners = new Vector3[4];
            _ui.SuddenRush.Card.GetWorldCorners(corners);
            float cardTop = corners[1].y;
            foreach (NeedRowView row in _ui.Needs.Rows.Where(r => r.IsVisible))
            {
                row.Rect.GetWorldCorners(corners);
                Assert.GreaterOrEqual(corners[0].y, cardTop - 0.01f, "Every need row stays above the Sudden rush card.");
            }
        }

        [UnityTest]
        public IEnumerator SuddenRush_OnceAWorkerCameThePromptDoesNotComeBackThisWave()
        {
            yield return StartWaveWithSuddenRush();
            SuddenRushPromptView prompt = _ui.SuddenRush;
            Assert.IsTrue(prompt.IsVisible);

            Assert.AreEqual(WorkerMoveResult.Moved, Game.MoveWorker(BuildingId.Reception, BuildingId.Restaurant));
            yield return null;
            Assert.IsFalse(prompt.IsVisible, "Handled: a Worker is there.");

            // The player leaves the Restaurant empty again later in the wave.
            Game.Tick(5);
            Assert.AreEqual(WorkerMoveResult.Moved, Game.MoveWorker(BuildingId.Restaurant, BuildingId.Reception));
            yield return null;
            Assert.IsFalse(Game.GetBuilding(BuildingId.Restaurant).HasWorker);
            Assert.IsFalse(prompt.IsVisible, "One rush, one challenge: the card doesn't show a second time in this wave.");
        }

        [UnityTest]
        public IEnumerator SuddenRush_IgnoreClosesThePromptAndTheGuestsStillCome()
        {
            yield return StartWaveWithSuddenRush();
            SuddenRushPromptView prompt = _ui.SuddenRush;
            Assert.IsTrue(prompt.IsVisible);

            prompt.IgnoreButton.onClick.Invoke();
            yield return null;
            Assert.IsFalse(prompt.IsVisible);

            for (int i = 0; i < 10; i++) Game.Tick(1);
            yield return null;
            Assert.IsFalse(prompt.IsVisible, "It doesn't come back.");
            Assert.AreEqual(12, Game.GetNeedStatus(NeedId.Food).Total, "The extra guests come anyway (Build doc §4.9).");
            Assert.GreaterOrEqual(Game.GetNeedStatus(NeedId.Food).Arrived, 3 + 6, "3 steady Food guests by 45 s, then all 6 extra ones by 55 s.");
        }
    }
}
