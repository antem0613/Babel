using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PCPlayerController : MonoBehaviour
{
    [ SerializeField] float speed = 3;

    [SerializeField] float jumpSpeed = 7;

    [SerializeField] float gravity = 15;

    [SerializeField] float fallSpeed = 10;

    [SerializeField] float initFallSpeed = 2;

    [SerializeField] Camera targetCamera;

    [SerializeField] PCPlayerPOV playerPOV;

    CharacterController characterController;

    Vector2 inputMove;
    float verticalVelocity;
    bool isGroundedPrev;
    bool firstJump = false;
    bool secondJump = false;

    [HideInInspector]
    public bool canMove = true;

    public void OnMove(InputAction.CallbackContext context)
    {
        inputMove = context.ReadValue<Vector2>();
    }

    public void OnJump(InputAction.CallbackContext context)
    {
        if (!context.performed || secondJump) return;

        if (characterController.isGrounded)
        {
            firstJump = true;
        }
        else if (firstJump)
        {
            secondJump = true;
        }

        verticalVelocity = jumpSpeed;
    }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        secondJump = false;
        isGroundedPrev = false;

        if (targetCamera == null)
            targetCamera = Camera.main;
    }

    private void Update()
    {
        var isGrounded = characterController.isGrounded;

        if (isGrounded && !isGroundedPrev)
        {
            firstJump = false;
            secondJump = false;
            verticalVelocity = -initFallSpeed;
        }
        else if (!isGrounded)
        {
            verticalVelocity -= gravity * Time.deltaTime;

            if (verticalVelocity < -fallSpeed)
                verticalVelocity = -fallSpeed;
        }

        isGroundedPrev = isGrounded;

        var moveVelocity = transform.forward * inputMove.y * speed + transform.right * inputMove.x * speed + transform.up * verticalVelocity;

        var moveDelta = moveVelocity * Time.deltaTime;

        if (canMove)
        {
            characterController.Move(moveDelta);
        }
    }

    public void SetPOVActive(bool active)
    {
        if (playerPOV != null)
        {
            playerPOV.enabled = active;
        }
    }
}