using UnityEngine;
#if ENABLE_INPUT_SYSTEM

using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
	public class StarterAssetsInputs : MonoBehaviour
	{
		[Header("Character Input Values")]
		public Vector2 move;
		public Vector2 look;
		public bool jump;
		public bool sprint;

		[Header("Movement Settings")]
		public bool analogMovement;

		[Header("Mouse Cursor Settings")]
		public bool cursorLocked = true;
		public bool cursorInputForLook = true;

#if ENABLE_INPUT_SYSTEM

		public void OnMove(InputValue value)
		{
            Vector2 moveVal = value.Get<Vector2>();
            // [Diagnostic] 입력 값 변화 확인 (0 포함)
            Debug.Log($"[StarterAssetsInputs] OnMove Received: {moveVal}");
            
			MoveInput(moveVal);
		}

		public void OnLook(InputValue value)
		{
			if(cursorInputForLook)
			{
				Vector2 lookVal = value.Get<Vector2>();
                if (lookVal.sqrMagnitude > 0)
                {
                    // Debug.Log($"[StarterAssetsInputs] OnLook Received: {lookVal}");
                }
				LookInput(lookVal);
			}
		}

		public void OnJump(InputValue value)
		{
			JumpInput(value.isPressed);
		}

		public void OnSprint(InputValue value)
		{
			SprintInput(value.isPressed);
		}
#endif


		public void MoveInput(Vector2 newMoveDirection)
		{
			move = newMoveDirection;
            if (move.sqrMagnitude > 0)
            {
                Debug.Log($"[StarterAssetsInputs] MoveInput Updated: {move}");
            }
		} 

		public void LookInput(Vector2 newLookDirection)
		{
			look = newLookDirection;
            if (look.sqrMagnitude > 0)
            {
                Debug.Log($"[StarterAssetsInputs] LookInput Updated: {look}");
            }
		}

		public void JumpInput(bool newJumpState)
		{
			jump = newJumpState;
		}

		public void SprintInput(bool newSprintState)
		{
			sprint = newSprintState;
		}

		private void OnApplicationFocus(bool hasFocus)
		{
			SetCursorState(cursorLocked);
		}

		private void SetCursorState(bool newState)
		{
			Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
		}
	}
	
}