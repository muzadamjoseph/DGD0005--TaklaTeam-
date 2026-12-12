using UnityEngine;

// Keeps the whole arena on screen in any window shape: a narrower window zooms out a little
// instead of cutting off the walls, so every player always sees the same picture.
[RequireComponent(typeof(Camera))]
public class ArenaCamera : MonoBehaviour
{
    [SerializeField] private float minHalfHeight = 6.5f;
    [SerializeField] private float halfWidth = 13.3f;   // from wall to wall, plus a little

    private Camera _cam;

    private void Awake() => _cam = GetComponent<Camera>();

    private void LateUpdate() => _cam.orthographicSize = Mathf.Max(minHalfHeight, halfWidth / _cam.aspect);
}
