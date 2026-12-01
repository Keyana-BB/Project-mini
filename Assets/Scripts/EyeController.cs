using UnityEngine;

public class EyeController : MonoBehaviour
{
    [Header("Rotation Settings")]
    public float rotationAngle = 90f;
    public float rotationSpeed = 90f;

    [Header("Position Settings")]
    public float positionMoveSpeed = 5f;
    public Transform[] irisPositions;

    private float elapsedTime;
    private int currentPositionIndex;

    private void Start()
    {
        transform.localRotation = Quaternion.identity;
        elapsedTime = 0f;
        currentPositionIndex = 0;
    }

    private void Update()
    {
        // Rotation
        elapsedTime += Time.deltaTime;

        float angle = Mathf.PingPong(elapsedTime * rotationSpeed + rotationAngle, rotationAngle * 2f) - rotationAngle;

        transform.localRotation = Quaternion.Euler(0f, 0f, angle);


        // Position
        if (irisPositions.Length == 0)
            return;

        transform.position = Vector3.MoveTowards(transform.position, irisPositions[currentPositionIndex].position, positionMoveSpeed * Time.deltaTime);

        // Check if destination has been reached
        if (transform.position == irisPositions[currentPositionIndex].position)
        {
            currentPositionIndex = Random.Range(0, irisPositions.Length);
        }
    }
}