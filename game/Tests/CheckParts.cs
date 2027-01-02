using Godot;

namespace Fe4.Game.Tests;

/// <summary>What each part of the checks runs.</summary>
/// <remarks>
/// A part runs in a game of its own, so its checks may only depend on those before them in the same part. A new check goes in the one
/// it is about, or in a new one of <see cref="Parts"/>. Forgetting it does not build, because nothing uses the method (IDE0051). That
/// only works for private methods, so all of them have to be.
/// </remarks>
public partial class InputCheck
{
    /// <summary>What tools/check_game.py runs, in this order.</summary>
    private (string Name, Func<Task> Check)[] Parts =>
    [
        ("unit-list", CheckUnitListPart),
        ("unit-list-letters", CheckUnitListLettersPart),
        ("notices", CheckNoticesPart),
        ("castle", CheckCastlePart),
        ("units", CheckUnitsPart),
        ("auto-end-turn", CheckAutoEndTurnPart),
        ("end-delay", CheckEndDelayPart),
        ("end-at-once", CheckEndAtOncePart),
        ("danger-zone", CheckDangerZonePart),
        ("marked-enemies", CheckMarkedEnemiesPart),
        ("talk-markers", CheckTalkMarkersPart),
        ("terrain", CheckTerrainPart),
        ("terrain-places", CheckTerrainPlacesPart),
        ("hints-mouse", CheckHintsOfMousePart),
        ("hints-keyboard", CheckHintsOfKeyboardPart),
        ("hints-gamepad", CheckHintsOfGamepadPart),
        ("strip", CheckStripPart),
        ("strip-windows", CheckStripWithWindowsPart),
        ("strip-fights", CheckStripWithFightsPart),
        ("strip-forecast", CheckStripWithForecastPart),
        ("strip-forecast-below", CheckStripWithForecastBelowPart),
        ("strip-castle", CheckStripWithCastlePart),
        ("strip-sheet", CheckStripWithSheetPart),
        ("strip-saves", CheckStripWithSavesPart),
        ("strip-letters", CheckStripWithLettersPart),
        ("strip-letters-hp", CheckStripWithLettersInHpPart),
        ("strip-letters-saves", CheckStripWithLettersInSavesPart),
        ("strip-letters-sheet", CheckStripWithLettersInSheetPart),
        ("strip-letters-forecast", CheckStripWithLettersInForecastPart),
        ("strip-letters-forecast-below", CheckStripWithLettersInForecastBelowPart),
        ("strip-letters-castle", CheckStripWithLettersInCastlePart),
        ("events", CheckEventsPart),
        ("conversation-log", CheckConversationLogPart),
        ("fight-notices", CheckFightNoticesPart),
        ("level-sound", CheckLevelSoundPart),
        ("map", CheckMapPart),
        ("ending", CheckEndingPart),
        ("saves", CheckSavesPart),
        ("settings", CheckSettingsPart),
        ("sound", CheckSoundPart),
        ("style", CheckStylePart),
        ("fight-style", CheckFightStylePart),
        ("forecast-style", CheckForecastStylePart),
        ("forecast-attacks", CheckForecastAttacksPart),
        ("forecast-places", CheckForecastPlacesPart),
        ("sheet-style", CheckSheetStylePart),
        ("castle-style", CheckCastleStylePart),
        ("full-screens", CheckFullScreensPart),
        ("title", CheckTitlePart),
        ("title-buttons", CheckTitleButtonsPart),
        ("opening", CheckOpeningPart),
        ("narration", CheckNarrationPart),
        ("letters", CheckLettersPart),
        ("letters-windows", CheckLettersInWindowsPart),
        ("letters-fights", CheckLettersInFightsPart),
        ("letters-log", CheckLettersInLogPart),
        ("letters-forecast", CheckLettersInForecastPart),
        ("letters-forecast-below", CheckLettersInForecastBelowPart),
        ("letters-sheet", CheckLettersInSheetPart),
        ("letters-castle", CheckLettersInCastlePart),
        ("letters-screens", CheckLettersInScreensPart),
        ("letters-ending", CheckLettersInEndingPart),
        ("japanese-windows", CheckJapaneseInWindowsPart),
        ("japanese-fights", CheckJapaneseInFightsPart),
        ("japanese-forecast", CheckJapaneseInForecastPart),
        ("japanese-forecast-below", CheckJapaneseInForecastBelowPart),
        ("japanese-sheet", CheckJapaneseInSheetPart),
        ("japanese-castle", CheckJapaneseInCastlePart),
        ("japanese-screens", CheckJapaneseInScreensPart),
    ];

    private Device[] Devices => [new Mouse(this), new Keyboard(this), new Gamepad(this)];

    /// <summary>The cursor, the camera, and moving and fighting on the map.</summary>
    private async Task CheckMapPart()
    {
        // The first ones measure how far it goes in some time, in the same game from one to the next.
        Engine.TimeScale = 1;
        await OpenGame();
        await Run(CheckCursorLook);
        await Run(CheckCursorKeys);
        await Run(CheckCameraKeys);
        await Run(CheckZoomKeys);
        await Run(CheckMouse);
        await Run(CheckGamepad);
        await Run(CheckUnitPanel);
        await Run(CheckPanelWithoutEnglishNames);
        await Run(CheckMenuFonts);
        Engine.TimeScale = 4;
        foreach (var device in Devices)
        {
            await Run(() => CheckTurn(device));
        }

        await Run(CheckJumps);
        await Run(CheckRoute);
        await Run(CheckClassicAttack);
        foreach (var device in Devices)
        {
            await Run(() => CheckClassicForecast(device));
            await Run(() => CheckModernForecast(device));
        }

        await Run(CheckForecastAtCastle);
        await Run(CheckCanceling);
        await Run(CheckCanto);
        await Run(CheckLooking);
        await Run(CheckBars);
    }

    /// <summary>The option that ends the turn once nobody is left to act.</summary>
    private async Task CheckAutoEndTurnPart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckAutoEndTurn(device));
        }

        await Run(() => CheckAutoEndTurnIsSeen(EndDelay, presses: 6));
        await Run(CheckAutoEndTurnInNextTurns);
        await Run(() => CheckAutoEndTurnOnce(EndDelay));
        await Run(() => CheckAutoEndTurnWaits(EndDelay));
        await Run(() => CheckAutoEndTurnInCastle(EndDelay));
        await Run(() => CheckAutoEndTurnAfterEvent(EndDelay));
        await Run(() => CheckAutoEndTurnWithoutOrders(EndDelay));
    }

    /// <summary>How long that option waits.</summary>
    private async Task CheckEndDelayPart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckEndDelayOption(device));
            await Run(() => CheckEndDelay(device));
        }

        await Run(() => CheckAutoEndTurnIsSeen(1, presses: 2));
    }

    /// <summary>What that option does without a wait, and when it changes in the middle of a turn.</summary>
    private async Task CheckEndAtOncePart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckEndAtOnce(device));
            await Run(() => CheckEndDelayChanges(device));
        }

        await Run(CheckAutoEndTurnIsTheSame);
        await Run(() => CheckAutoEndTurnOnce(0));
        await Run(() => CheckAutoEndTurnWaits(0));
        await Run(() => CheckAutoEndTurnInCastle(0));
        await Run(() => CheckAutoEndTurnAfterEvent(0));
        await Run(() => CheckAutoEndTurnWithoutOrders(0));
    }

    /// <summary>The option that shows where the enemies can attack.</summary>
    private async Task CheckDangerZonePart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckDangerZone(device));
        }

        await Run(CheckDangerZoneStartsHidden);
        foreach (var device in Devices)
        {
            await Run(() => CheckDangerZoneInEvents(device));
        }

        await Run(CheckDangerZoneWhileSwitching);
        await Run(CheckDangerZoneInSortie);
        await Run(CheckDangerZoneElsewhere);
        await Run(CheckDangerZoneInsideCastle);
        await Run(CheckDangerZoneChangesNothing);
        await Run(CheckDangerZoneWithDrags);
    }

    /// <summary>The enemies marked to see only their part of the danger zone.</summary>
    private async Task CheckMarkedEnemiesPart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckMarkedEnemies(device));
        }

        await Run(CheckMarkedEnemiesElsewhere);
        await Run(CheckMarkedEnemiesNextToTalks);
        await Run(CheckMarkingLeavesTheCamera);
        await Run(CheckMarkedEnemiesChangeNothing);
    }

    /// <summary>The option that marks who can talk with whom.</summary>
    private async Task CheckTalkMarkersPart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckTalkMarkers(device));
        }

        await Run(CheckTalkMarkersInAFight);
        await Run(CheckTalkMarkersOfTheChapter);
        await Run(CheckTalkMarkersInTheCastle);
        await Run(CheckTalkMarkersAtTheEdges);
        await Run(CheckTalkMarkersChangeNothing);
    }

    /// <summary>The window that tells the terrain under the cursor, and its option.</summary>
    private async Task CheckTerrainPart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckTerrainWindow(device));
            await Run(() => CheckTerrainOption(device));
        }

        await Run(CheckTerrainOfCastles);
        await Run(CheckTerrainWithoutEnglish);
        await Run(CheckTerrainIsSteady);
    }

    /// <summary>That it covers nothing, in every size.</summary>
    private async Task CheckTerrainPlacesPart() => await Run(CheckTerrainInPlace);

    /// <summary>What the game says that each button does, with each device.</summary>
    private async Task CheckHintsOfMousePart()
    {
        await Run(CheckShortNames);
        await Run(CheckLastDevice);
        await Run(() => CheckHints(InputDevice.Mouse));
    }

    private async Task CheckHintsOfKeyboardPart() => await Run(() => CheckHints(InputDevice.Keyboard));

    private async Task CheckHintsOfGamepadPart() => await Run(() => CheckHints(InputDevice.Gamepad));

    /// <summary>The option that shows them, and what it does to the map.</summary>
    private async Task CheckStripPart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckStripOption(device));
        }

        await Run(CheckZoomWithStrip);
        await Run(CheckMouseAboveStrip);
        await Run(CheckClicksOnStrip);
        await Run(CheckMapAboveStrip);
        await Run(CheckStripInEnemyTurn);
        await Run(CheckHurryingWhoLeaves);
        await Run(CheckStripGoesAway);
    }

    /// <summary>With the controls on the screen, everything fits in what they leave.</summary>
    private Task CheckStripWithWindowsPart() => WithControls(CheckStyledWindows, CheckControlsOverMap, CheckOptionsInAnotherSize);

    private Task CheckStripWithFightsPart() => WithControls(CheckFightWindows, CheckWeaponInPlace, CheckHpWindowsInPlace, CheckLowerWindows, CheckTerrainInPlace);

    private Task CheckStripWithForecastPart() => WithControls(CheckForecastAtTheSide);

    private Task CheckStripWithForecastBelowPart() => WithControls(CheckForecastBelow);

    private Task CheckStripWithLettersInForecastPart() => WithOriginalLetters(() => WithControls(CheckForecastAtTheSide));

    private Task CheckStripWithLettersInForecastBelowPart() => WithOriginalLetters(() => WithControls(CheckForecastBelow));

    private Task CheckStripWithCastlePart() => WithControls(CheckCastleFits, CheckTownFits, CheckTownInAnotherSize);

    private Task CheckStripWithSheetPart() => WithControls(CheckSheetFits, CheckItemValuesInPlace);

    private Task CheckStripWithSavesPart() => WithControls(CheckSavesFit);

    /// <summary>The same with the letters of the original.</summary>
    private Task CheckStripWithLettersPart() => WithOriginalLetters(
        () => WithControls(CheckStyledWindows, CheckControlsOverMap));

    private Task CheckStripWithLettersInHpPart() => WithOriginalLetters(() => WithControls(CheckHpWindowsInPlace));

    private Task CheckStripWithLettersInSavesPart() => WithOriginalLetters(() => WithControls(CheckSavesFit));

    private Task CheckStripWithLettersInSheetPart() => WithOriginalLetters(() => WithControls(CheckSheetFits, CheckItemValuesInPlace));

    private Task CheckStripWithLettersInCastlePart() => WithOriginalLetters(() => WithControls(CheckCastleFits, CheckTownFits));

    /// <summary>The conversations and the events of the prologue.</summary>
    private async Task CheckEventsPart()
    {
        await Run(CheckConversationsFit);
        foreach (var input in SceneInputs())
        {
            await Run(() => CheckSceneInput(input));
        }

        await Run(CheckSkippedEvents);
        foreach (var device in Devices)
        {
            await Run(() => CheckTalks(device));
        }

        foreach (var (device, input) in Devices.Zip(SceneInputs()))
        {
            await Run(() => CheckMeetingAtHome(device, input));
        }

        await Run(CheckEveryEvent);
    }

    /// <summary>The option to read again what was said in an event.</summary>
    private async Task CheckConversationLogPart()
    {
        await Run(CheckLogSaysAll);
        foreach (var input in LogInputs())
        {
            await Run(() => CheckLogOff(input));
            await Run(() => CheckLog(input));
        }

        await Run(CheckLogOption);
        await Run(CheckLogStopsTheEvent);
        await Run(CheckLogAfterHurrying);
        await Run(CheckLogStopsTheSound);
        await Run(CheckLogWithoutWords);
        await Run(CheckLogFits);
        // It has to be the last, because what it checks is how the game closes.
        await Run(CheckLogGoesAway);
    }

    /// <summary>The castles, the town and the villages.</summary>
    private async Task CheckCastlePart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckPlaces(device));
            await Run(() => CheckCastle(device));
            await Run(() => CheckCastleWindow(device));
            await Run(() => CheckTown(device));
            await Run(() => CheckVisit(device));
            await Run(() => CheckGifts(device));
        }

        await Run(CheckCastleKeys);
        await Run(CheckTownKeys);
        await Run(CheckManyGifts);
        await Run(CheckHomeGate);
    }

    /// <summary>What a unit does with its items, its sheet and its experience.</summary>
    private async Task CheckUnitsPart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckHealing(device));
            await Run(() => CheckEquipping(device));
            await Run(() => CheckSheet(device));
        }

        await Run(CheckClicksOnTargets);
        await Run(CheckSheetKeys);
        await Run(CheckEquippingElsewhere);
        await Run(CheckExperience);
        await Run(CheckDrainingHp);
    }

    /// <summary>The title, the saves and the data that does not open.</summary>
    private async Task CheckSavesPart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckSaving(device));
        }

        await Run(CheckUnusableSaves);
        await Run(CheckFailedOpenings);
        await Run(CheckNothingIsLeftToCollect);
        await Run(CheckChangedMap);
    }

    /// <summary>The options and the window of the controls.</summary>
    private async Task CheckSettingsPart()
    {
        await Run(CheckOptions);
        foreach (var device in Devices)
        {
            await Run(() => CheckOptionsFromMap(device));
        }

        await Run(CheckControlNames);
        foreach (var device in Devices)
        {
            await Run(() => CheckControls(device));
        }

        await Run(CheckControlsFit);
        await Run(CheckOptionsInAnotherSize);
        await Run(CheckDamagedSettings);
    }

    /// <summary>How long the notices last, and what hurries them. They wait as long as the original.</summary>
    private async Task CheckNoticesPart()
    {
        await Run(CheckNotices);
        await Run(CheckHurriedNotices);
        await Run(CheckCastleNotice);
    }

    /// <summary>The same for those of a fight.</summary>
    private async Task CheckFightNoticesPart() => await Run(CheckFightNotices);

    private async Task CheckLevelSoundPart()
    {
        await Run(CheckLevelSound);
        await Run(CheckBrokenStaff);
    }

    /// <summary>The music and the effects.</summary>
    private async Task CheckSoundPart()
    {
        await Run(CheckMusic);
        await Run(CheckCastleMusic);
        await Run(CheckFightSounds);
        await Run(CheckMenuSounds);
        await Run(CheckStepsAfterAccepting);
        // It has to be the last, because what it checks is how the game closes.
        await SoundUntilTheEnd();
    }

    /// <summary>The look of the windows, in every size.</summary>
    private async Task CheckStylePart()
    {
        await Run(CheckPixels);
        await Run(CheckStyledWindows);
        await Run(CheckWindowsInAnotherSize);
        await Run(CheckLetters);
        await Run(CheckRomScreen);
        await Run(CheckPhoneRomScreen);
    }

    /// <summary>The same for the conversations and what a fight shows.</summary>
    private async Task CheckFightStylePart()
    {
        await Run(CheckFightWindows);
        await Run(CheckWeaponInPlace);
        await Run(CheckDialogueBoxes);
        await Run(CheckLettersOfFight);
        await Run(CheckGauge);
        await Run(CheckClickOnPhase);
        await Run(CheckHpWindowsInPlace);
        await Run(CheckLowerWindows);
    }

    /// <summary>The same for the forecast, in its two places.</summary>
    private async Task CheckForecastStylePart() => await Run(() => CheckForecastInPlace());

    /// <summary>That the forecast covers nobody who fights.</summary>
    private async Task CheckForecastAttacksPart()
    {
        await Run(CheckForecastSeesBoth);
        await Run(CheckForecastAfterChanges);
        await Run(CheckForecastWithoutRoom);
    }

    /// <summary>The same wherever the camera is.</summary>
    private async Task CheckForecastPlacesPart() => await Run(CheckForecastPlaces);

    /// <summary>The same for the sheet of a unit, and for the full screens of the original.</summary>
    private async Task CheckSheetStylePart()
    {
        await Run(CheckScreenPictures);
        await Run(CheckSheetFits);
        await Run(CheckSheetPortraits);
        await Run(CheckItemValuesInPlace);
        await Run(CheckSheetLetters);
    }

    /// <summary>The same for the castle and the town.</summary>
    private async Task CheckCastleStylePart()
    {
        await Run(CheckLargeDrawings);
        await Run(CheckCastleFits);
        await Run(CheckTownFits);
        await Run(CheckTownInAnotherSize);
        await Run(CheckCastleLetters);
    }

    /// <summary>The same for the saved games and the end of the game.</summary>
    private async Task CheckFullScreensPart()
    {
        await Run(CheckSavesFit);
        await Run(CheckSaveLetters);
        await Run(CheckSword);
        await Run(CheckGameOver);
    }

    /// <summary>What gets to the menu of the title. It waits as long as the title takes.</summary>
    private async Task CheckTitleButtonsPart() => await Run(CheckTitleButtons);

    /// <summary>The title, until it has its menu, and what is seen and heard with it.</summary>
    private async Task CheckTitlePart()
    {
        await Run(CheckTitleTimes);
        await Run(CheckTitleFits);
        await Run(CheckTitleList);
        await Run(CheckTitleMusic);
        await Run(CheckTitleWithoutEnglish);
    }

    /// <summary>What comes before the map of a new game.</summary>
    private async Task CheckOpeningPart()
    {
        await Run(CheckWholeOpening);
        await Run(CheckSkippedOpening);
        await Run(CheckSkippedEnd);
        await Run(CheckOpeningFits);
        await Run(CheckOpeningOfSavedGame);
        await Run(CheckOpeningWithoutEnglish);
    }

    /// <summary>The narration over the map of the continent, which is one of those screens.</summary>
    private async Task CheckNarrationPart()
    {
        await Run(CheckNarrationButtons);
        await Run(CheckNarrationSkipButton);
        await Run(CheckNarrationHurry);
        await Run(CheckNarrationFits);
        await Run(CheckNarrationLetters);
        await Run(CheckNarrationColors);
        await Run(CheckNarrationSpeed);
        await Run(CheckNarrationWithoutEnglish);
    }

    /// <summary>The option of the letters of the original.</summary>
    private async Task CheckLettersPart()
    {
        await Run(CheckFontOption);
        await Run(CheckLetterPixels);
        await Run(CheckDialogueLines);
    }

    /// <summary>With them, everything fits as with the game's own.</summary>
    private Task CheckLettersInWindowsPart() =>
        WithOriginalLetters(CheckStyledWindows, CheckWindowsInAnotherSize, CheckControlsFit, CheckTitleFits);

    /// <summary>The same for the conversations and what a fight shows.</summary>
    private Task CheckLettersInFightsPart() => WithOriginalLetters(
        CheckFightWindows, CheckWeaponInPlace, CheckHpWindowsInPlace, CheckLowerWindows, CheckDialogueBoxes, Conversations, CheckNarrationLetters, CheckTerrainInPlace);

    /// <summary>The same for what was said in an event.</summary>
    private Task CheckLettersInLogPart() => WithOriginalLetters(CheckLogFits);

    /// <summary>The same for the forecast.</summary>
    private Task CheckLettersInForecastPart() => WithOriginalLetters(CheckForecastAtTheSide);

    /// <summary>The same for the forecast in its other place, which would take too long in the same part.</summary>
    private Task CheckLettersInForecastBelowPart() => WithOriginalLetters(CheckForecastBelow);

    private Task CheckForecastAtTheSide() => CheckForecastInPlace(ForecastPlace.Side);

    private Task CheckForecastBelow() => CheckForecastInPlace(ForecastPlace.Bottom);

    /// <summary>The same for the sheet of a unit.</summary>
    private Task CheckLettersInSheetPart() => WithOriginalLetters(CheckSheetFits, CheckItemValuesInPlace);

    /// <summary>The same for the castle and the town.</summary>
    private Task CheckLettersInCastlePart() => WithOriginalLetters(CheckCastleFits, CheckTownFits, CheckTownInAnotherSize);

    /// <summary>The same for the saved games and the end of the game.</summary>
    private Task CheckLettersInScreensPart() => WithOriginalLetters(CheckSavesFit, CheckGameOver);

    /// <summary>The same for losing and winning.</summary>
    private Task CheckLettersInEndingPart() => WithOriginalLetters(CheckDefeat, CheckVictory);

    /// <summary>The same with only the Japanese letters.</summary>
    private Task CheckJapaneseInWindowsPart() => WithJapaneseLetters(CheckStyledWindows, CheckWindowsInAnotherSize, CheckControlsFit, CheckTitleFits);

    /// <summary>The same with only the Japanese letters.</summary>
    private Task CheckJapaneseInScreensPart() => WithJapaneseLetters(CheckSavesFit);

    /// <summary>The same with only the Japanese letters.</summary>
    private Task CheckJapaneseInFightsPart() => WithJapaneseLetters(CheckFightWindows, CheckWeaponInPlace, CheckHpWindowsInPlace, CheckLowerWindows, CheckTerrainInPlace);

    /// <summary>The same with only the Japanese letters.</summary>
    private Task CheckJapaneseInForecastPart() => WithJapaneseLetters(CheckForecastAtTheSide);

    /// <summary>The same with only the Japanese letters.</summary>
    private Task CheckJapaneseInForecastBelowPart() => WithJapaneseLetters(CheckForecastBelow);

    /// <summary>The same with only the Japanese letters.</summary>
    private Task CheckJapaneseInSheetPart() => WithJapaneseLetters(CheckSheetFits, CheckItemValuesInPlace);

    /// <summary>The same with only the Japanese letters.</summary>
    private Task CheckJapaneseInCastlePart() => WithJapaneseLetters(CheckCastleFits, CheckTownFits, CheckTownInAnotherSize);

    private async Task Conversations()
    {
        await OpenTitle();
        CheckConversationsFit();
    }

    /// <summary>Losing and winning the prologue.</summary>
    private async Task CheckEndingPart()
    {
        await Run(CheckDefeat);
        await Run(CheckVictory);
    }

    private async Task CheckOptionsFromMap(Device device)
    {
        await OpenGame();
        await device.OpenMapMenu();
        await device.ChooseOption("Options");
        // All of them are seen at once.
        Check(OpenedMenu.FindChildren("*", nameof(ScrollContainer), true, false).Count == 0);
        await CheckGeneralOptions(device, device.ChooseOption, () => OpenedMenu);
        await device.Back();
        Check(MenuText == MapMenu);
    }
}
