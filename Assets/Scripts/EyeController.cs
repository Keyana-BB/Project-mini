using UnityEngine;

public class IrisRotation : MonoBehaviour
{
    public float rotationAngle = 90f;
    public float rotationSpeed = 90f;

    private float elapsedTime;

    private void Start()
    {
        transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
        elapsedTime = 0f;
    }

    private void Update()
    {
        elapsedTime += Time.deltaTime;

        float angle = Mathf.PingPong(elapsedTime * rotationSpeed + rotationAngle, rotationAngle * 2f) - rotationAngle;

        transform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}