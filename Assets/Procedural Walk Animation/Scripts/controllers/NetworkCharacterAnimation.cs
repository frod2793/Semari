using UnityEngine;
using Fusion;

namespace StarterAssets
{
    [RequireComponent(typeof(ThirdPersonController))]
    public class NetworkCharacterAnimation : NetworkBehaviour
    {
        [SerializeField]
        private Animator _animator;
        private ThirdPersonController _controller;

        // Animation IDs
        private int _animIDSpeed;
        private int _animIDGrounded;
        private int _animIDJump;
        private int _animIDFreeFall;
        private int _animIDMotionSpeed;

        private void Awake()
        {
            _controller = GetComponent<ThirdPersonController>();
            AssignAnimationIDs();
        }

        private void AssignAnimationIDs()
        {
            _animIDSpeed = Animator.StringToHash("Speed");
            _animIDGrounded = Animator.StringToHash("Grounded");
            _animIDJump = Animator.StringToHash("Jump");
            _animIDFreeFall = Animator.StringToHash("FreeFall");
            _animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
        }

        private void Update()
        {
            // 네트워크 객체가 유효하지 않으면 업데이트 하지 않음 (안전장치)
            if (Object == null || !Object.IsValid || _animator == null || _controller == null) return;

            // [Optimization] 상태 변화를 감지하여 매 프레임 업데이트
            // ThirdPersonController의 [Networked] 변수들을 읽어와서 Animator에 반영합니다.
            // 로컬 플레이어 및 Proxy 모두 상태를 시각화합니다.
            
            _animator.SetBool(_animIDGrounded, _controller.Grounded);
            _animator.SetBool(_animIDJump, _controller.IsJumping);
            _animator.SetBool(_animIDFreeFall, _controller.IsFreeFalling);
            _animator.SetFloat(_animIDSpeed, _controller.AnimationBlend);
            _animator.SetFloat(_animIDMotionSpeed, _controller.MotionSpeed);
        }
    }
}
