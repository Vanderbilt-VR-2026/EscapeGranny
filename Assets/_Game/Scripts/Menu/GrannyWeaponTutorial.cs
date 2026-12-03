// GrannyWeaponTutorial.cs
//
// Granny's briefing, shown after she confirms a weapon and before she's dropped into the house. A
// slideshow that looks and works exactly like the prisoner's (see BriefingSlideshow): MISSION,
// CONTROLS, THE HUNT, then YOUR <WEAPON> with the text and video for the weapon she picked.
// BACK on the first slide returns to the weapon picker.
// In any text, {fuse} is replaced with the bomb's fuse time and {cooldown} with the weapon cooldown.
//
// Videos: Controls reuses the prisoner's Tutorial_Controls clip. THE HUNT shows a "coming soon"
// placeholder until a Tutorial_Hunt clip is added. Each weapon slide uses Tutorial_Axe / _Knife /
// _Gun / _Bomb. Drop a clip with that name into Assets/_Game/Video/ and rebuild the menu, or drag it
// into the matching Video field on GrannyTutorialPanel.
//
// Setup: Tools > Escape Granny > Build Main Menu builds this panel (GrannyTutorialPanelBuilder copies
// the prisoner's briefing so both match) and fills in every field.

using UnityEngine;

public class GrannyWeaponTutorial : BriefingSlideshow
{
    [Tooltip("Keep in sync with Fuse Time on the Bomb script on Bomb_Root (2.5 s by default).")]
    [SerializeField] private float bombFuseSeconds = 2.5f;
    [Tooltip("Keep in sync with Attack Cooldown on the weapon scripts (10 s on every weapon).")]
    [SerializeField] private float weaponCooldownSeconds = 10f;

    [Header("Slides shown for every weapon")]
    [SerializeField] private Slide mission = new Slide("MISSION",
        "•  Find the Prisoner and kill them before they escape and before time runs out.\n" +
        "•  The Prisoner wins if they unlock the front door and get out.\n" +
        "•  If time runs out, nobody wins.");

    [SerializeField] private Slide controls = new Slide("CONTROLS",
        "•  LEFT joystick: walk\n" +
        "•  RIGHT joystick: turn\n" +
        "•  Side GRIP button: grab and hold your weapon\n" +
        "•  TRIGGER: use your weapon (gun) and press menu buttons",
        "Tutorial_Controls");

    [SerializeField] private Slide hunt = new Slide("THE HUNT",
        "•  You're slower than the Prisoner, so listen for them.\n" +
        "•  Doors, drawers, dropped things and footsteps all make noise.\n" +
        "•  The Prisoner can hide in beds and lockers. Check them.",
        "Tutorial_Hunt");

    [Header("Last slide: the weapon she picked")]
    [TextArea(1, 3)]
    [SerializeField] private string gripRule =
        "•  Keep holding GRIP. Dropping your weapon makes noise.";

    [SerializeField] private Slide axe = new Slide("YOUR AXE",
        "•  Swing hard to strike. Two hits kill.\n" +
        "•  After a hit, wait {cooldown} seconds before it can hurt again.\n" +
        "•  It's heavy, so you walk a little slower while holding it.",
        "Tutorial_Axe");

    [SerializeField] private Slide knife = new Slide("YOUR KNIFE",
        "•  Swing hard to strike. Two hits kill.\n" +
        "•  After a hit, wait {cooldown} seconds before it can hurt again.\n" +
        "•  It's light, so you walk a little faster while holding it.",
        "Tutorial_Knife");

    [SerializeField] private Slide gun = new Slide("YOUR GUN",
        "•  Aim, then pull the TRIGGER to shoot.\n" +
        "•  10 bullets for the whole round. Three hits kill.\n" +
        "•  You can fire once every {cooldown} seconds. The shot is heard across the house.",
        "Tutorial_Gun");

    [SerializeField] private Slide bomb = new Slide("YOUR BOMB",
        "•  Hold the bomb. Pull the pin out with your OTHER controller (GRIP).\n" +
        "•  Throw it. It explodes {fuse} s after leaving your hand.\n" +
        "•  Kills within 1.5 m, wounds farther out (two wounds kill).\n" +
        "•  A new bomb appears in your hand {cooldown} s after each throw.",
        "Tutorial_Bomb");

    protected override Slide[] GetSlides()
    {
        var weapon = GameSession.Instance != null ? GameSession.Instance.SelectedWeapon : WeaponType.None;
        Slide picked = weapon switch
        {
            WeaponType.Axe => axe,
            WeaponType.Knife => knife,
            WeaponType.Gun => gun,
            WeaponType.Bomb => bomb,
            _ => null,
        };
        if (picked == null) return new[] { mission, controls, hunt };

        // The grip rule goes under every weapon's own text.
        var last = new Slide(picked.title, picked.text + "\n" + gripRule)
        {
            hasVideo = picked.hasVideo,
            video = picked.video,
            videoFile = picked.videoFile,
        };
        return new[] { mission, controls, hunt, last };
    }

    protected override void OnBackFromFirstSlide()
    {
        if (menuController != null) menuController.ShowGrannyLoadout();
    }

    protected override string FillIn(string text) => text
        .Replace("{fuse}", bombFuseSeconds.ToString("0.#"))
        .Replace("{cooldown}", weaponCooldownSeconds.ToString("0.#"));
}
