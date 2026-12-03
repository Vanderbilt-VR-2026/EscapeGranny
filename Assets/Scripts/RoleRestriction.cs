using Fusion;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Put on every weapon (Allowed Role = Granny) and on the key (Allowed Role = Prisoner).
/// Blocks hovering and grabbing for the wrong role. Leaves the existing grab component untouched.
/// </summary>
[RequireComponent(typeof(XRBaseInteractable))]
public class RoleRestriction : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
{
    public PlayerRole allowedRole;

    public bool canProcess => isActiveAndEnabled;

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Allowed();
    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => Allowed();

    void Awake()
    {
        var interactable = GetComponent<XRBaseInteractable>();
        interactable.selectFilters.Add(this);
        interactable.hoverFilters.Add(this);
    }

    bool Allowed() => CurrentLocalRole() == allowedRole;

    static PlayerRole CurrentLocalRole()
    {
        // Online: the role the network assigned to this headset's player.
        var net = NetworkRoleSelect.Instance;
        if (net != null && net.IsReady && net.Runner != null)
            return net.RoleOf(net.Runner.LocalPlayer);

        // Offline (house opened on its own): the role picked in the menu.
        if (GameSession.Instance != null)
            return GameSession.Instance.SelectedRole;

        return PlayerRole.None;
    }
}