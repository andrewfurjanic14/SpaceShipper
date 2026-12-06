using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceShippers.Scripts.Enemy
{
    /// <summary>
    /// Kamikaze behaviour for the bomber enemy. When it gets close to the player it arms and
    /// fades from its normal color to yellow while the fuse burns, then blows up: it damages
    /// everything in the blast radius and removes itself. Add this to the bomber prefab
    /// (next to its Health).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Bomber : MonoBehaviour
    {
        [SerializeField] private float _triggerDistance = 8f;
        [SerializeField] private float _fuseTime = 2f;
        [SerializeField] private Color _armedColor = new Color(1f, 0.92f, 0.1f);

        [SerializeField] private float _blastRadius = 25f;
        [SerializeField] private float _damage = 40f;
        [Range(0f, 1f)]
        [SerializeField] private float _edgeDamage = 0.25f;
        [SerializeField] private float _knockback = 0f;
        [SerializeField] private LayerMask _damageMask;
        [SerializeField] private bool _giveScoreOnDetonation = false;

        [SerializeField] private GameObject _explosionPrefab;
        [SerializeField] private float _explosionLifetime = 5f;
        [SerializeField] private AudioClip _explosionSound;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP shaders
        private static readonly int ColorId = Shader.PropertyToID("_Color"); // Built-in shaders

        private struct Tint
        {
            public Renderer Renderer;
            public int MaterialIndex;
            public int PropertyId;
            public Color StartColor;
        }

        private readonly List<Tint> _tints = new List<Tint>();
        private MaterialPropertyBlock _block;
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
            _block = new MaterialPropertyBlock();
            CollectTints();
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

            // Burn the fuse, fading red -> yellow (it doesn't tick while the game is paused)
            var timer = 0f;
            while (timer < _fuseTime)
            {
                // Shot down during the fuse: it dies like a normal enemy, no blast
                if (_health.IsDead)
                {
                    SetTint(0f);
                    yield break;
                }

                if (_gameManager == null || !_gameManager.GamePaused)
                    timer += Time.deltaTime;

                SetTint(Mathf.Clamp01(timer / _fuseTime));
                yield return null;
            }

            SetTint(1f);
            Explode();
        }

        /// >Finds every mesh color we can fade, remembering its original color
        private void CollectTints()
        {
            foreach (var rend in GetComponentsInChildren<Renderer>())
            {
                // Only the ship's meshes (not particles, trails or sprites)
                if (!(rend is MeshRenderer) && !(rend is SkinnedMeshRenderer)) continue;

                var materials = rend.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (material == null) continue;

                    var propertyId = material.HasProperty(BaseColorId) ? BaseColorId
                                   : material.HasProperty(ColorId) ? ColorId
                                   : -1;
                    if (propertyId < 0) continue;

                    _tints.Add(new Tint
                    {
                        Renderer = rend,
                        MaterialIndex = i,
                        PropertyId = propertyId,
                        StartColor = material.GetColor(propertyId)
                    });
                }
            }
        }

        /// 0 = original color, 1 = armed color
        private void SetTint(float t)
        {
            foreach (var tint in _tints)
            {
                if (tint.Renderer == null) continue;

                tint.Renderer.GetPropertyBlock(_block, tint.MaterialIndex);
                _block.SetColor(tint.PropertyId, Color.Lerp(tint.StartColor, _armedColor, t));
                tint.Renderer.SetPropertyBlock(_block, tint.MaterialIndex);
            }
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

        // Yellow = arming distance, red = blast radius 
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, _triggerDistance);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, _blastRadius);
        }
    }
}