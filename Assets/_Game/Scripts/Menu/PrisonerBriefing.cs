// PrisonerBriefing.cs
//
// The prisoner's briefing, as a short slideshow: MISSION, CONTROLS, THE KEY, HIDING, ESCAPE.
// How the slides, buttons and videos work: see BriefingSlideshow (Granny's tutorial uses the same).
// BACK on the first slide returns to the role screen. {time} in any slide's text is replaced with the
// round length, e.g. "5:00".
//
// To add a video later, either drag the clip into the slide's Video field on PrisonerBriefPanel, or
// put it in Assets/_Game/Video/ named like the slide's Video File (e.g. Tutorial_Hiding.mp4) and
// rebuild the menu (Tools > Escape Granny > Build Main Menu finds it by that name).
//
// Controls named in the text match the project's input settings (XRI Default Input Actions):
// side GRIP grabs and selects, TRIGGER presses menu buttons, LEFT joystick moves (and, pushed
// forward, leaves a hiding spot), RIGHT joystick turns.
//
// Setup: Tools > Escape Granny > Build Main Menu builds this panel and wires everything.

using UnityEngine;

public class PrisonerBriefing : BriefingSlideshow
{
    [Tooltip("Round length in seconds. Keep in sync with the round timer (300 s = 5 minutes).")]
    [SerializeField] private float roundSeconds = 300f;

    [SerializeField] private Slide[] slides =
    {
        new Slide("MISSION",
            "•  Find the key and escape through the locked front door.\n" +
            "•  You have {time}. If time runs out, nobody wins.\n" +
            "•  Stay quiet. Granny can hear doors, drawers and footsteps."),
        new Slide("CONTROLS",
            "•  LEFT joystick: walk\n" +
            "•  RIGHT joystick: turn\n" +
            "•  Side GRIP button: grab and hold things\n" +
            "•  TRIGGER: press menu buttons",
            "Tutorial_Controls"),
        new Slide("THE KEY",
            "•  The key is hidden somewhere new every round.\n" +
            "•  Search inside things: open chests, cabinets and drawers.\n" +
            "•  Hold GRIP to pick it up. Keep holding: dropping it makes noise."),
        new Slide("HIDING",
            "•  Hide in beds, lockers and more.\n" +
            "•  Point at a hiding spot until HIDE appears, then press GRIP.\n" +
            "•  Push the LEFT joystick forward to come out.",
            "Tutorial_Hiding"),
        new Slide("ESCAPE",
            "•  The front door is locked with a padlock.\n" +
            "•  Grab the padlock with your other hand (GRIP).\n" +
            "•  Bring the key up to the padlock to unlock it, then get out.",
            "Tutorial_Padlock"),
    };

    protected override Slide[] GetSlides() => slides;

    protected override void OnBackFromFirstSlide()
    {
        if (menuController != null) menuController.ShowRoleSelect();
    }

    protected override string FillIn(string text)
    {
        int seconds = Mathf.RoundToInt(roundSeconds);
        return text.Replace("{time}", $"{seconds / 60}:{seconds % 60:00}");
    }
}
