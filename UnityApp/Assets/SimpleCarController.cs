using UnityEngine;

public class SimpleCarController : MonoBehaviour
{
    public float moveSpeed = 12f;
    public float turnSpeed = 90f;
    private string _cmd = "Stop";

    public void ExecuteCommand(string cmd) => _cmd = cmd;

    void Update()
    {
        if (_cmd == "Stop") return;
        if (_cmd == "Forward") transform.position += transform.forward * moveSpeed * Time.deltaTime;
        else if (_cmd == "Backward") transform.position -= transform.forward * moveSpeed * Time.deltaTime;
        else if (_cmd == "Left") transform.Rotate(Vector3.up, -turnSpeed * Time.deltaTime);
        else if (_cmd == "Right") transform.Rotate(Vector3.up, turnSpeed * Time.deltaTime);
    }
}