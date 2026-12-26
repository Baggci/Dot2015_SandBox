using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector2 offset = new Vector2(0f, 1f);
    [SerializeField] private float smoothTime = 0.15f;

    [Header("Level bounds (world units)")]
    [SerializeField] private float levelLeft = 0f;
    [SerializeField] private float levelRight = 100f;
    [SerializeField] private float levelBottom = 0f;
    [SerializeField] private float levelTop = 20f;

    private Camera cam;
    private Vector3 velocity;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    private void Start()
    {
        if (target != null) transform.position = GetGoalPosition();
    }

    private void LateUpdate()
    {
        if (target == null) return;
        transform.position = Vector3.SmoothDamp(transform.position, GetGoalPosition(), ref velocity, smoothTime);
    }

    private Vector3 GetGoalPosition()
    {
        Vector3 goal = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);

        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;

        goal.x = ClampAxis(goal.x, levelLeft + halfWidth, levelRight - halfWidth);
        goal.y = ClampAxis(goal.y, levelBottom + halfHeight, levelTop - halfHeight);
        return goal;
    }

    private float ClampAxis(float value, float min, float max)
    {
        if (min > max) return (min + max) / 2f;
        return Mathf.Clamp(value, min, max);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Vector3 center = new Vector3((levelLeft + levelRight) / 2f, (levelBottom + levelTop) / 2f, 0f);
        Vector3 size = new Vector3(levelRight - levelLeft, levelTop - levelBottom, 0f);
        Gizmos.DrawWireCube(center, size);
    }
}
