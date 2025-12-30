using UnityEngine;
using UnityEngine.InputSystem;
using Fusion;

namespace StarterAssets
{
    public class NetworkCameraHandler : NetworkBehaviour
    {
        [Header("Cinemachine")]
        [Tooltip("카메라가 추적할 Cinemachine Virtual Camera의 타겟")]
        public GameObject CinemachineCameraTarget;

        [Tooltip("카메라가 위로 이동할 수 있는 최대 각도 (도)")]
        public float TopClamp = 70.0f;

        [Tooltip("카메라가 아래로 이동할 수 있는 최대 각도 (도)")]
        public float BottomClamp = -30.0f;

        [Tooltip("카메라 각도 오버라이드. 카메라 위치 고정 시 미세 조정에 유용합니다.")]
        public float CameraAngleOverride = 0.0f;

        [Tooltip("모든 축에 대해 카메라 위치 고정")]
        public bool LockCameraPosition = false;


        // cinemachine
        private float _cinemachineTargetYaw;
        private float _cinemachineTargetPitch;
        private const float _threshold = 0.01f;

        private StarterAssetsInputs _input;
        private ThirdPersonController _controller;
        private GameObject _mainCamera;
        
#if ENABLE_INPUT_SYSTEM
        private PlayerInput _playerInput;
#endif

        private bool IsCurrentDeviceMouse
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return _playerInput != null && _playerInput.currentControlScheme == "KeyboardMouse";
#else
                return false;
#endif
            }
        }

        private void Awake()
        {
            // get a reference to our main camera
            if (_mainCamera == null)
            {
                _mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
            }
            
            _input = GetComponent<StarterAssetsInputs>();
            _controller = GetComponent<ThirdPersonController>();
#if ENABLE_INPUT_SYSTEM
            _playerInput = GetComponent<PlayerInput>();
#endif
            // [Fix] 카메라가 멀어지는 문제 해결
            // CinemachineCameraTarget은 반드시 플레이어의 자식 오브젝트여야 합니다. 
            // 그래야 플레이어가 이동할 때 타겟도 같이 이동하여 카메라가 따라옵니다.
            // 전역 오브젝트(태그로 찾은 것)를 할당하면 플레이어만 이동하고 타겟은 제자리에 있어 카메라가 멀어집니다.
            if (CinemachineCameraTarget == null)
            {
                var child = transform.Find("PlayerCameraRoot");
                if (child == null)
                {
                    // 없으면 생성
                    GameObject root = new GameObject("PlayerCameraRoot");
                    root.transform.SetParent(transform);
                    root.transform.localPosition = new Vector3(0f, 1.375f, 0f); // 일반적인 눈높이 오프셋
                    root.transform.localRotation = Quaternion.identity;
                    child = root.transform;
                    Debug.Log("[NetworkCameraHandler] 'PlayerCameraRoot' created and assigned automatically.");
                }
                
                CinemachineCameraTarget = child.gameObject;
            }

        }

        private void Start()
        {
            if (CinemachineCameraTarget != null)
            {
                _cinemachineTargetYaw = CinemachineCameraTarget.transform.rotation.eulerAngles.y;
            }
        }

        private void LateUpdate()
        {
            // 로컬 플레이어(InputAuthority)만 카메라를 제어합니다.
            if (Object != null && !Object.HasInputAuthority) return;

            CameraRotation();
        }

        private void CameraRotation()
        {
            // if there is an input and camera position is not fixed
            if (_input.look.sqrMagnitude >= _threshold && !LockCameraPosition)
            {
                //Don't multiply mouse input by Time.deltaTime;
                float deltaTimeMultiplier = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;

                _cinemachineTargetYaw += _input.look.x * deltaTimeMultiplier;
                _cinemachineTargetPitch += _input.look.y * deltaTimeMultiplier;
            }

            // clamp our rotations so our values are limited 360 degrees
            _cinemachineTargetYaw = ClampAngle(_cinemachineTargetYaw, float.MinValue, float.MaxValue);
            _cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);

            // Cinemachine will follow this target
            if (CinemachineCameraTarget != null)
            {
                CinemachineCameraTarget.transform.rotation = Quaternion.Euler(_cinemachineTargetPitch + CameraAngleOverride,
                    _cinemachineTargetYaw, 0.0f);
            }

            // [Dependency] Controller에 현재 뷰 각도 전달
            if (_controller != null && _mainCamera != null)
            {
                _controller.ViewYaw = _mainCamera.transform.eulerAngles.y;
            }
        }

        private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
        {
            if (lfAngle < -360f) lfAngle += 360f;
            if (lfAngle > 360f) lfAngle -= 360f;
            return Mathf.Clamp(lfAngle, lfMin, lfMax);
        }
    }
}
