using Babel.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PC プレイヤーの一人称視点。左右は本体（このオブジェクト）を、上下は首（neck）を回す。
/// </summary>
public class PCPlayerPOV : MonoBehaviour
{
    public Transform neck;

    // 感度・上下の限界・視野角は BabelTuning（Babel/Tuning ウィンドウ）で調整する
    static BabelTuning T => BabelTuning.Current;

    float rotationX = 0f;
    Vector2 inputLook;

    private void OnEnable()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        inputLook = Vector2.zero;
    }

    public void OnLook(InputAction.CallbackContext context)
    {
        inputLook = context.ReadValue<Vector2>();
    }

    /// <summary>PlayerInput を使わない場合の入力（PCInputRouter から毎フレーム）。</summary>
    public void SetLookInput(Vector2 look)
    {
        inputLook = look;
    }

    /// <summary>首の上下角度を直接設定する（下向きが正）。</summary>
    public void SetPitch(float pitch)
    {
        rotationX = Mathf.Clamp(pitch, -T.pitchLimit, T.pitchLimit);
        neck.localRotation = Quaternion.Euler(rotationX, 0, 0);
    }

    void Update()
    {
        // 以前は縦方向だけ画面のアスペクト比を掛けていたため、縦横で感度が違っていた。
        float yaw = inputLook.x * T.mouseSensitivity;
        float pitch = inputLook.y * T.mouseSensitivity;

        transform.Rotate(0, yaw, 0);

        rotationX = Mathf.Clamp(rotationX - pitch, -T.pitchLimit, T.pitchLimit);
        neck.localRotation = Quaternion.Euler(rotationX, 0, 0);
    }
}
