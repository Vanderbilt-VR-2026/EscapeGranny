using System;
using System.Collections;
using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// The networked start menu: who is Granny, who is the Prisoner, Granny's weapon, and who pressed READY.
/// Flow: Lobby (2/2) → the lobby controller loads the start menu for both → the first player to claim a
/// role gets it (it greys out for the other) → Granny picks a weapon → both press READY → the master
/// loads the house → each player is placed at a random spawn for their role, and only Granny's chosen
/// weapon appears, in her hand, for both players to see.
/// The round ends when the Prisoner dies, escapes, or time runs out: both see the result, then both go
/// back to the Lobby, which leads to the start menu again.
/// The menu scripts don't talk to Fusion themselves: LocalRoleClaimService and MenuController use this
/// when it exists, and work offline as before when it doesn't (MainMenu opened on its own).
/// Setup: put this on the "Fusion Player Spawner and Lobby Controller" prefab (next to that script), and
/// set House Scene Build Index. Build list: 0 Lobby Scene, 1 MainMenu, 2 House_Bishal.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class NetworkRoleSelect : NetworkBehaviour
{
    public static NetworkRoleSelect Instance { get; private set; }

    // Raised on every headset when a claim, the weapon or a READY changes, so the menu can refresh.
    public static event Action Changed;

    [Tooltip("Build index of the house (File > Build Profiles > Scene List).")]
    [SerializeField] private int houseSceneBuildIndex = 2;
    [Tooltip("Seconds to wait for the headset to report tracking before placing the player anyway.")]
    [SerializeField, Min(0f)] private float maxTrackingWait = 2.5f;
    [Tooltip("Seconds the result (YOU WON / YOU LOST) shows before both players go back to the Lobby.")]
    [SerializeField, Min(0f)] private float resultSeconds = 6f;
    [Tooltip("Seconds between the Prisoner getting out of the front door and the result showing.")]
    [SerializeField, Min(0f)] private float escapeSeconds = 5f;

    [Networked, OnChangedRender(nameof(RaiseChanged))] public PlayerRef GrannyPlayer { get; private set; }
    [Networked, OnChangedRender(nameof(RaiseChanged))] public PlayerRef PrisonerPlayer { get; private set; }
    [Networked, OnChangedRender(nameof(RaiseChanged))] public WeaponType GrannyWeapon { get; private set; }
    [Networked, OnChangedRender(nameof(RaiseChanged))] public NetworkBool GrannyReady { get; private set; }
    [Networked, OnChangedRender(nameof(RaiseChanged))] public NetworkBool PrisonerReady { get; private set; }
    // The floor each starts on this round (-1 basement, 0 ground, 1 upper); never the same floor.
    [Networked] public int GrannyFloor { get; private set; }
    [Networked] public int PrisonerFloor { get; private set; }

    // How the round ended, and when (shared network time) both players go back to the Lobby.
    [Networked, OnChangedRender(nameof(ShowResult))] public RoundResult Result { get; private set; }
    [Networked] private float ReturnTime { get; set; }

    // The Prisoner unlocked the front door. Opens it on both headsets.
    [Networked, OnChangedRender(nameof(OpenFrontDoor))] public NetworkBool FrontDoorOpen { get; private set; }

    // True once Fusion has connected this object, so its values and RPCs can be used.
    public bool IsReady => Object && Object.IsValid;

    public PlayerRole RoleOf(PlayerRef player) =>
        player == PlayerRef.None ? PlayerRole.None :
        player == GrannyPlayer ? PlayerRole.Granny :
        player == PrisonerPlayer ? PlayerRole.Prisoner : PlayerRole.None;

    // True if a player OTHER than this headset's holds the role.
    public bool IsTakenByOther(PlayerRole role)
    {
        var holder = role == PlayerRole.Granny ? GrannyPlayer : role == PlayerRole.Prisoner ? PrisonerPlayer : PlayerRef.None;
        return holder != PlayerRef.None && holder != Runner.LocalPlayer;
    }

    private NetworkEvents events;
    private bool loadingScene;

    public override void Spawned()
    {
        Instance = this;
        events = Runner.GetComponent<NetworkEvents>();
        events.OnSceneLoadDone.AddListener(SceneLoaded);
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (Instance == this) Instance = null;
        if (events) events.OnSceneLoadDone.RemoveListener(SceneLoaded);
    }

    private void RaiseChanged() => Changed?.Invoke();

    // ---- Called by the menu on this headset ----

    // PlayerRole.None gives up this player's role.
    public void RequestClaim(PlayerRole role) => RpcClaim(Runner.LocalPlayer, role);

    public void RequestReady(PlayerRole role, WeaponType weapon) => RpcReady(Runner.LocalPlayer, role, weapon);

#if UNITY_EDITOR
    // Testing alone with a headset + the Editor: the Editor player has no controllers to click the VR
    // menu, so in the start menu press P (Prisoner, ready) or G (Granny with the gun, ready) instead.
    // 1-4 also make the Editor Granny with the Axe, Knife, Gun or Bomb.
    private void Update()
    {
        var keys = UnityEngine.InputSystem.Keyboard.current;
        var lobby = FusionPlayerSpawnerAndLobbyController.Instance;
        if (keys == null || !IsReady || lobby == null || SceneManager.GetActiveScene().buildIndex != lobby.GameSceneBuildIndex) return;

        if (keys.pKey.wasPressedThisFrame) EditorPick(PlayerRole.Prisoner, WeaponType.None);
        else if (keys.gKey.wasPressedThisFrame || keys.digit3Key.wasPressedThisFrame) EditorPick(PlayerRole.Granny, WeaponType.Gun);
        else if (keys.digit1Key.wasPressedThisFrame) EditorPick(PlayerRole.Granny, WeaponType.Axe);
        else if (keys.digit2Key.wasPressedThisFrame) EditorPick(PlayerRole.Granny, WeaponType.Knife);
        else if (keys.digit4Key.wasPressedThisFrame) EditorPick(PlayerRole.Granny, WeaponType.Bomb);
    }

    private void EditorPick(PlayerRole role, WeaponType weapon)
    {
        if (IsTakenByOther(role)) { Debug.Log($"[NetworkRoleSelect] {role} is already taken."); return; }
        if (GameSession.Instance != null)
        {
            GameSession.Instance.SelectedRole = role;
            GameSession.Instance.SelectedWeapon = weapon;
        }
        RequestClaim(role);
        RequestReady(role, weapon);
        FloatingMessage.Show($"Editor: {role} {(weapon != WeaponType.None ? weapon.ToString() : "")}, ready", Color.white);
    }
#endif

    // Called by whichever headset sees the round end.
    public void RequestEndRound(RoundResult result) => RpcEndRound(result);

    // Runs on both headsets when the result arrives.
    private void ShowResult()
    {
        if (Result == RoundResult.None) return;
        if (RoundTimer.Instance != null) RoundTimer.Instance.Hide();
        StartCoroutine(ShowResultPanel(Result, RoleOf(Runner.LocalPlayer)));
    }

    // An escape is decided the moment the Prisoner is out, but they get a few seconds outside first.
    private IEnumerator ShowResultPanel(RoundResult result, PlayerRole role)
    {
        if (result == RoundResult.PrisonerWon) yield return new WaitForSeconds(escapeSeconds);
        // The other player may have left meanwhile, which takes everyone back to the Lobby early.
        if (SceneManager.GetActiveScene().buildIndex == houseSceneBuildIndex) RoundEndScreen.ShowResult(result, role);
    }

    public void RequestOpenFrontDoor() => RpcOpenFrontDoor();

    private void OpenFrontDoor()
    {
        if (!FrontDoorOpen) return;
        var door = FindFirstObjectByType<EscapeDoor>();
        if (door != null) door.OpenFromNetwork();
    }

    // ---- Run on the master (state authority), who decides for both ----

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RpcOpenFrontDoor() => FrontDoorOpen = true;

    // The first result wins, so a kill and an escape at the same moment can't both count.
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RpcEndRound(RoundResult result)
    {
        if (Result != RoundResult.None || SceneManager.GetActiveScene().buildIndex != houseSceneBuildIndex) return;
        ReturnTime = Runner.SimulationTime + resultSeconds + (result == RoundResult.PrisonerWon ? escapeSeconds : 0f);
        Result = result;
        Debug.Log($"[NetworkRoleSelect] Round over: {result}");
    }

    // First come, first served: a role already held by the other player is refused.
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RpcClaim(PlayerRef player, PlayerRole role)
    {
        if (role == PlayerRole.Granny && GrannyPlayer != PlayerRef.None && GrannyPlayer != player) return;
        if (role == PlayerRole.Prisoner && PrisonerPlayer != PlayerRef.None && PrisonerPlayer != player) return;

        // Changing roles: let go of the old one first.
        if (GrannyPlayer == player) { GrannyPlayer = PlayerRef.None; GrannyReady = false; GrannyWeapon = WeaponType.None; }
        if (PrisonerPlayer == player) { PrisonerPlayer = PlayerRef.None; PrisonerReady = false; }

        if (role == PlayerRole.Granny) GrannyPlayer = player;
        if (role == PlayerRole.Prisoner) PrisonerPlayer = player;
        Debug.Log($"[NetworkRoleSelect] {player} claimed {role}");
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RpcReady(PlayerRef player, PlayerRole role, WeaponType weapon)
    {
        if (role == PlayerRole.Granny && GrannyPlayer == player)
        {
            GrannyWeapon = weapon;
            GrannyReady = true;
        }
        else if (role == PlayerRole.Prisoner && PrisonerPlayer == player)
        {
            PrisonerReady = true;
        }
        else
        {
            Debug.LogWarning($"[NetworkRoleSelect] {player} pressed READY as {role} but doesn't hold that role.");
        }
    }

    // The master starts the round once both are ready, and takes everyone back to the Lobby when it's
    // over or a player leaves.
    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || loadingScene || Runner.IsSceneManagerBusy) return;
        var lobby = FusionPlayerSpawnerAndLobbyController.Instance;
        if (lobby == null) return;
        int scene = SceneManager.GetActiveScene().buildIndex;

        if (scene == lobby.GameSceneBuildIndex && GrannyReady && PrisonerReady)
        {
            // Each round starts the two players on two different floors, picked at random.
            SpawnFinder.PickTwoFloors(out int grannyFloor, out int prisonerFloor);
            GrannyFloor = grannyFloor;
            PrisonerFloor = prisonerFloor;
            LoadScene(houseSceneBuildIndex);
        }
        else if (scene == houseSceneBuildIndex)
        {
            bool resultShown = Result != RoundResult.None && Runner.SimulationTime >= ReturnTime;
            if (resultShown || Runner.ActivePlayers.Count() < 2) LoadScene(lobby.LobbySceneBuildIndex);
        }
    }

    private void LoadScene(int buildIndex)
    {
        loadingScene = true;
        Runner.LoadScene(SceneRef.FromIndex(buildIndex), LoadSceneMode.Single);
    }

    private void SceneLoaded(NetworkRunner runner)
    {
        loadingScene = false;
        var lobby = FusionPlayerSpawnerAndLobbyController.Instance;
        int scene = SceneManager.GetActiveScene().buildIndex;

        // Back in the Lobby: a new round, so everyone picks again.
        if (HasStateAuthority && lobby != null && scene == lobby.LobbySceneBuildIndex)
        {
            GrannyPlayer = PrisonerPlayer = PlayerRef.None;
            GrannyWeapon = WeaponType.None;
            GrannyReady = PrisonerReady = false;
            Result = RoundResult.None;
            FrontDoorOpen = false;
        }

        if (scene == houseSceneBuildIndex) StartCoroutine(PlaceLocalPlayer());
    }

    // In the house: put this headset's player at a random spawn for their role, then show Granny's weapon.
    private IEnumerator PlaceLocalPlayer()
    {
        // The lobby controller moves the rig while spawning our avatar; wait for that so we move it last.
        float waited = 0f;
        while (Runner.GetPlayerObject(Runner.LocalPlayer) == null && waited < 5f)
        {
            yield return null;
            waited += Time.unscaledDeltaTime;
        }

        var role = RoleOf(Runner.LocalPlayer);
        var rig = GameObject.Find("XR Origin (XR Rig)");
        if (rig != null && role != PlayerRole.None && FindStart(role, out Vector3 spot, out float yaw, out string where))
        {
            OfflineGameLauncher.MoveRig(rig, spot, Quaternion.Euler(0f, yaw, 0f));

            // The player may stand away from the centre of their play area, so put the HEAD on the spot
            // once the headset is tracking (same as the offline launcher). The rig stays on the floor.
            var cam = rig.GetComponentInChildren<Camera>();
            if (cam != null)
            {
                int trackedFrames = 0;
                waited = 0f;
                while (trackedFrames < 2 && waited < maxTrackingWait)
                {
                    yield return null;
                    trackedFrames = HeadsetMenuPlacer.IsHeadsetTracked() ? trackedFrames + 1 : 0;
                    waited += Time.unscaledDeltaTime;
                }
                OfflineGameLauncher.PutHeadOn(rig, cam.transform, spot, yaw);
            }
            Debug.Log($"[NetworkRoleSelect] {role} placed at {where}");
            if (role == PlayerRole.Granny) rig.AddComponent<GrannyStaysInside>();
        }

        RoundTimer.StartRound(RoundTimer.DefaultRoundSeconds);

        // Only Granny's chosen weapon exists in the house; both players switch it on so both see it.
        if (GrannyWeapon == WeaponType.None) yield break;
        GrannyWeaponHolder.Show(GrannyWeapon);
        if (role != PlayerRole.Granny) yield break;

        // Granny's headset must OWN the weapon on the network before it goes in her hand. Otherwise the
        // owner (the master client) keeps sending its old position, and the weapon snaps back to where
        // it lies in the house.
        var weapon = GrannyWeaponHolder.Find(GrannyWeapon);
        var weaponObject = weapon != null ? weapon.GetComponent<NetworkObject>() : null;
        if (weaponObject != null)
        {
            waited = 0f;
            while (!weaponObject.IsValid && waited < 3f) { yield return null; waited += Time.unscaledDeltaTime; }
            if (weaponObject.IsValid && !weaponObject.HasStateAuthority)
            {
                weaponObject.RequestStateAuthority();
                waited = 0f;
                while (!weaponObject.HasStateAuthority && waited < 3f) { yield return null; waited += Time.unscaledDeltaTime; }
            }
            Debug.Log($"[NetworkRoleSelect] Granny owns the {GrannyWeapon}: {weaponObject.HasStateAuthority}");
        }

        // Put it in her hand, and keep trying until she really holds it. The rig switches a controller off
        // while it's asleep or lying on a table, so it can take a while before there's a hand to put it in.
        var grab = weapon != null ? weapon.GetComponentInChildren<XRGrabInteractable>(true) : null;
        while (grab != null && !grab.isSelected && Result == RoundResult.None)
        {
            if (GameObject.Find("XR Origin (XR Rig)/Camera Offset/Right Controller") != null)
                GrannyWeaponHolder.Equip(GrannyWeapon);
            yield return new WaitForSeconds(0.5f);
        }
        Debug.Log($"[NetworkRoleSelect] Granny is holding the {GrannyWeapon}: {grab != null && grab.isSelected}");
    }

    // Where this player starts: a random safe spot on their own floor (Granny and the Prisoner never
    // share a floor), or one of the role's spawn markers if no safe spot is found.
    private bool FindStart(PlayerRole role, out Vector3 spot, out float yaw, out string where)
    {
        int floor = role == PlayerRole.Granny ? GrannyFloor : PrisonerFloor;
        if (SpawnFinder.TryFind(floor, out spot, out yaw))
        {
            where = $"a random spot on floor {floor} {spot}";
            return true;
        }

        var markers = OfflineGameLauncher.FindSpawns(role == PlayerRole.Granny ? "Granny Spawns" : "Prisoner Spawns");
        if (markers.Count == 0)
        {
            yaw = 0f;
            where = null;
            return false;
        }
        var marker = markers[UnityEngine.Random.Range(0, markers.Count)];
        spot = marker.position;
        yaw = marker.eulerAngles.y;
        where = $"{marker.name} (no safe random spot found on floor {floor})";
        return true;
    }
}
