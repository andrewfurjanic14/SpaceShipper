using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceShippers.Scripts.Enemy
{
    // Kamikaze behaviour for the bomber enemy. When it gets close to the player it arms,
    // then blows up after a short fuse: it damages everything in the blast radius and
    // removes itself.

    [RequireComponent(typeof(Health))]
    public class Bomber : MonoBehaviour
    {
 
        [SerializeField] private float _triggerDistance = 8f;
        [SerializeField] private float _fuseTime = 0.5f;

        [SerializeField] private float _blastRadius = 25f;
        [SerializeField] private float _damage = 40f;
        [Tooltip("Damage multiplier at the very edge of the blast. 1 = same damage everywhere, 0 = fades to nothing.")]
        [Range(0f, 1f)]
        [SerializeField] private float _edgeDamage = 0.25f;
        [SerializeField] private float _knockback = 0f;
        [SerializeField] private LayerMask _damageMask;
        [SerializeField] private bool _giveScoreOnDetonation = false;

        [Tooltip("e.g. a red light or glow.")]
        [SerializeField] private GameObject _armedVisual;
        [SerializeField] private GameObject _explosionPrefab;
        [SerializeField] private float _explosionLifetime = 5f;
        [SerializeField] private AudioClip _explosionSound;

        private Health _health;
        private GameManager _gameManager;
        private bool _armed;

        private void Reset()
        {
            _damageMask = LayerMask.GetMask("Player");
        }

        private void Awake()
        {
            _health = GetComponent<Health>();
            _gameManager = FindAnyObjectByType<GameManager>();

            if (_armedVisual != null)
                _armedVisual.SetActive(false);
        }

        private void Update()
        {
            if (_armed || _health.IsDead) return;
            if (_gameManager == null || _gameManager.GamePaused || _gameManager.player == null) return;

            var distance = Vector3.Distance(transform.position, _gameManager.player.transform.position);
            if (distance <= _triggerDistance)
                StartCoroutine(DetonateRoutine());
        }

        private IEnumerator DetonateRoutine()
        {
            _armed = true;
            if (_armedVisual != null)
                _armedVisual.SetActive(true);

            // start fuse
            var timer = 0f;
            while (timer < _fuseTime)
            {
                // Shot down during the fuse: it dies like a normal enemy, no blast
                if (_health.IsDead)
                {
                    if (_armedVisual != null) _armedVisual.SetActive(false);
                    yield break;
                }

                if (_gameManager == null || !_gameManager.GamePaused)
                    timer += Time.deltaTime;

                yield return null;
            }

            Explode();
        }

        private void Explode()
        {
            var center = transform.position;

            // Find the closest point of each damageable object to the blast
            var closest = new Dictionary<Health, float>();
            foreach (var hit in Physics.OverlapSphere(center, _blastRadius, _damageMask))
            {
                var target = hit.GetComponentInParent<Health>();
                if (target == null || target == _health) continue;

                var distance = Vector3.Distance(center, hit.bounds.ClosestPoint(center));
                if (!closest.TryGetValue(target, out var best) || distance < best)
                    closest[target] = distance;
            }

            // Damage each one once, weaker the farther it is from the blast
            foreach (var pair in closest)
            {
                var target = pair.Key;
                var falloff = Mathf.Lerp(1f, _edgeDamage, Mathf.Clamp01(pair.Value / _blastRadius));
                target.TakeDamage(_damage * falloff);

                if (_knockback > 0f && target.TryGetComponent(out Rigidbody rb) && !rb.isKinematic)
                    rb.AddExplosionForce(_knockback, center, _blastRadius, 0f, ForceMode.Impulse);
            }

            // Effects
            if (_explosionPrefab != null)
            {
                var fx = Instantiate(_explosionPrefab, center, Quaternion.identity);
                Destroy(fx, _explosionLifetime);
            }
            if (_explosionSound != null)
                AudioSource.PlayClipAtPoint(_explosionSound, center);

            // Die through Health so everything else (like the wave counter) sees a normal death,
            // then remove the bomber so it leaves no wreck behind.
            if (!_giveScoreOnDetonation)
                _health.ScoreGivenOnDeath = 0f;
            _health.TakeDamage(_health.Current + 1f);
            Destroy(gameObject);
        }

        // Yellow = arming distance, red = blast radius (select the bomber in the Scene view)
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, _triggerDistance);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, _blastRadius);
        }
    }
}