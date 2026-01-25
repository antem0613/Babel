using UnityEngine;
using UnityEngine.InputSystem;

public class PCPlayerPOV : MonoBehaviour
{
    public Transform neck;
    public float sensitivity = 0.5f;
    public float minVertical = -60.0f;
    public float maxVertical = 60.0f;

    float rotationX = 0f;
    Vector2 inputLook;
    float aspectRatio;

    // ゲーム開始時に呼ばれる
    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        aspectRatio = (float)Screen.width / Screen.height;
    }

    private void OnEnable()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void OnLook(InputAction.CallbackContext context)
    {
        inputLook = context.ReadValue<Vector2>();
    }

    // 毎フレーム実行される
    void Update()
    {
        float mouseX = inputLook.x * sensitivity;
        float mouseY = inputLook.y * sensitivity * aspectRatio;

        transform.Rotate(0, mouseX, 0);

        // Neck（首）の回転（上下）
        rotationX -= mouseY;
        rotationX = Mathf.Clamp(rotationX, minVertical, maxVertical);
        neck.localRotation = Quaternion.Euler(rotationX, 0, 0);
    }
}
