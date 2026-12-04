// InvisibleWallGizmo.cs
//
// Draws an outline around every box collider under this object in the Scene view, so the team can see
// where the invisible walls are. Nothing is drawn in the game or on the headset.
// MenuAreaWalls adds it to "Menu Area Walls (invisible)" in the start menu and the lobby.

using UnityEngine;

public class InvisibleWallGizmo : MonoBehaviour
{
    [SerializeField] private Color color = new Color(1f, 0.3f, 0.2f, 0.9f);

    private void OnDrawGizmos()
    {
        Gizmos.color = color;
        foreach (var box in GetComponentsInChildren<BoxCollider>())
        {
            Gizmos.matrix = box.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);
        }
        Gizmos.matrix = Matrix4x4.identity;
    }
}
