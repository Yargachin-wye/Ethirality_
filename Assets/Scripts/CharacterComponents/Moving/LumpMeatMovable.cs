using Audio;
using CharacterComponents.Animations;
using CharacterComponents.CharacterStat;
using CharacterComponents.Food;
using Constants;
using Managers;
using UniRx;
using UniRxEvents.GamePlay;
using UnityEngine;
using Utilities;

namespace CharacterComponents.Moving
{
    [RequireComponent(typeof(Eater))]
    public class LumpMeatMovable : BaseCharacterComponent
    {
        [SerializeField] private LumpMeatAnimator lumpMeatAnimator;
        [SerializeField] private float dashDelay;
        [SerializeField] private float dashTime;
        [SerializeField] private float rotationSpeed;
        [SerializeField] private float decelerationRate;
        [SerializeField] private float powerDash;
        [SerializeField] private int dashDmg = 1;
        [Space]
        [SerializeField] private Eater eater;

        private bool _isFreeze;
        private bool _isDash;
        private bool _isFirstFreeze = true;
        private float _gravityScale;
        private Vector2 _lookDirection;
        private float _dashTimer = 0;
        private float _dashDelayDelayTimer = 0;
        public float DashDelayTimer => _dashDelayDelayTimer;
        public float DashDelay => dashDelay;
        public float DashTime => dashTime;
        public int DashDmg => dashDmg;
        public float PowerDash => powerDash;

        public bool IsFreeze => _isFreeze;
        public bool IsDashing => _dashTimer > 0;

        public void OnValidate()
        {
            if (eater == null) eater = GetComponent<Eater>();
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawRay(transform.position, _lookDirection.normalized * 2);
        }

        private void FixedUpdate()
        {
            if (GameplayPause.IsPaused) return;

            if (_dashDelayDelayTimer > 0)
            {
                _dashDelayDelayTimer -= Time.fixedDeltaTime;
                MessageBroker.Default.Publish(new UpdateDashTimerEvent { DashTimer = _dashDelayDelayTimer / dashDelay });
            }
            if (_dashTimer > 0)
            {
                _dashTimer -= Time.fixedDeltaTime;
                

                _isDash = true;
                if (_dashTimer <= 0)
                {
                    if (lumpMeatAnimator.IsJawOpen) lumpMeatAnimator.CloseJaw();
                }
            }
            else
            {
                _isDash = false;
            }

            if (_isFreeze)
            {
                character.rb2D.angularVelocity = 0;
                if (_lookDirection.sqrMagnitude > 0.0001f)
                {
                    float angle = Mathf.Atan2(_lookDirection.y, _lookDirection.x) * Mathf.Rad2Deg;
                    character.rb2D.MoveRotation(Mathf.LerpAngle(character.rb2D.rotation, angle,
                        Mathf.Clamp01(Time.fixedDeltaTime * rotationSpeed)));
                }

                character.rb2D.velocity = Vector2.Lerp(character.rb2D.velocity, Vector2.zero,
                    1 - decelerationRate);
            }
        }

        public void Look(Vector2 direction)
        {
            _lookDirection = -direction;

            if (direction.magnitude < Inputer.JoysickMinMagnitude)
            {
                if (lumpMeatAnimator.IsJawOpen) lumpMeatAnimator.CloseJaw();
            }
            else
            {
                if (DashDelayTimer <= 0 && !lumpMeatAnimator.IsJawOpen) lumpMeatAnimator.OpenJaw();
            }
        }

        public void Freeze(bool freeze, Vector2 v2)
        {
            _isFreeze = freeze;
            _lookDirection = Vector2.zero;

            if (_isFreeze)
            {
                character.rb2D.gravityScale = 0;
                if (_isFirstFreeze)
                {
                    _isFirstFreeze = false;
                }
            }
            else
            {
                if (!_isFirstFreeze)
                {
                    _isFirstFreeze = true;
                }

                character.rb2D.gravityScale = _gravityScale;
            }
        }

        public void Push(Vector2 v2, float power)
        {
            if (!lumpMeatAnimator.IsJawOpen) lumpMeatAnimator.OpenJaw();
            _dashDelayDelayTimer = dashDelay;
            _dashTimer = dashTime;
            MessageBroker.Default.Publish(new UpdateDashTimerEvent { DashTimer = _dashDelayDelayTimer / dashDelay });
            character.rb2D.velocity = Vector2.zero;
            character.rb2D.AddForce(transform.right.normalized * power, ForceMode2D.Impulse);
        }

        public void ResetDashCooldown()
        {
            _dashDelayDelayTimer = 0;
            MessageBroker.Default.Publish(new UpdateDashTimerEvent { DashTimer = 0 });
        }

        public void Dash(Vector2 v2)
        {
            if (_dashDelayDelayTimer > 0) return;
            _dashDelayDelayTimer = dashDelay;
            
            AudioManager.Instance.PlaySound(AudioConst.Whoosh, AudioChannel.VFX, transform.position);
            
            _dashTimer = dashTime;
            MessageBroker.Default.Publish(new UpdateDashTimerEvent { DashTimer = _dashDelayDelayTimer / dashDelay });
            character.rb2D.velocity = Vector2.zero;
            character.rb2D.AddForce(transform.right.normalized * powerDash, ForceMode2D.Impulse);
        }

        public override void Init()
        {
            _gravityScale = character.rb2D.gravityScale;
            MessageBroker.Default.Publish(new UpdateDashTimerEvent { DashTimer = 0 });
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!_isDash) return;

            BaseFood food = other.GetComponent<BaseFood>();
            Stats stats = other.GetComponent<Stats>();


            if (stats == null) return;
            if (food != null)
            {
                if (stats.CurrentHealth - dashDmg <= 1)
                {
                    eater.Eat(food);
                    stats.Dead();
                }
                else
                {
                    stats.Damage(dashDmg, transform.position, character.rb2D.velocity);
                }
            }
            else
            {
                stats.Damage(dashDmg, transform.position, character.rb2D.velocity);
            }
        }

        public void SetDmg(int dmg)
        {
            dashDmg = dmg;
        }

        public void SetDashDelay(float dashSpeed)
        {
            dashDelay = dashSpeed;
        }
    }
}