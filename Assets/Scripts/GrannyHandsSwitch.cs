using UnityEngine;

// Shows the hand models for the local player's role, and the normal controller models when there is no role yet.
// Put this on the XR Origin and fill in the slots.
public class GrannyHandsSwitch : MonoBehaviour
{
    [Header("Normal controller models")]
    [SerializeField] private GameObject leftControllerVisual;
    [SerializeField] private GameObject rightControllerVisual;

    [Header("Granny hands")]
    [SerializeField] private GameObject leftHand;
    [SerializeField] private GameObject rightHand;

    [Header("Prisoner hands")]
    [SerializeField] private GameObject prisonerLeftHand;
    [SerializeField] private GameObject prisonerRightHand;

    private float nextCheck;

    // The hand model for a role, so NetworkAvatarBody can copy it onto the OTHER player's avatar
    // (the models here are only on this headset's own rig). Null if that slot is empty.
    public GameObject HandModel(PlayerRole role, bool left)
    {
        if (role == PlayerRole.Granny) return left ? leftHand : rightHand;
        if (role == PlayerRole.Prisoner) return left ? prisonerLeftHand : prisonerRightHand;
        return null;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.25f;
        Apply(CurrentRole());
    }

    private static PlayerRole CurrentRole()
    {
        // Networked game: the local player's avatar knows the role.
        foreach (var body in FindObjectsByType<NetworkAvatarBody>(FindObjectsSortMode.None))
        {
            var net = body.Object;
            if (net != null && net.IsValid && net.HasStateAuthority) return body.Role;
        }
        // Offline / menu: the role chosen on the menu screen.
        var session = GameSession.Instance;
        return session != null ? session.SelectedRole : PlayerRole.None;
    }

    private void Apply(PlayerRole role)
    {
        bool granny = role == PlayerRole.Granny;
        bool prisoner = role == PlayerRole.Prisoner;

        if (leftHand != null) leftHand.SetActive(granny);
        if (rightHand != null) rightHand.SetActive(granny);
        // The Prisoner's real arms (PrisonerArms) replace these hands when they're showing.
        bool prisonerHands = prisoner && !PrisonerArms.ShowingOwnArms;
        if (prisonerLeftHand != null) prisonerLeftHand.SetActive(prisonerHands);
        if (prisonerRightHand != null) prisonerRightHand.SetActive(prisonerHands);

        // Controller models show only when no hands are showing.
        bool showControllers = !granny && !prisoner;
        if (leftControllerVisual != null) leftControllerVisual.SetActive(showControllers);
        if (rightControllerVisual != null) rightControllerVisual.SetActive(showControllers);
    }
}