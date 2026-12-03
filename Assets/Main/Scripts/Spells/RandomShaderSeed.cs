using UnityEngine;

namespace Game.Spells
{
    public sealed class RandomShaderSeed : MonoBehaviour
    {
        private static readonly int SeedId = Shader.PropertyToID("_Seed");

        [SerializeField] private string _property = "_Seed";
        [SerializeField] private Vector2 _range = new(0f, 100f);

        private void Awake()
        {
            int id = _property == "_Seed" ? SeedId : Shader.PropertyToID(_property);
            var block = new MaterialPropertyBlock();
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                renderer.GetPropertyBlock(block);
                block.SetFloat(id, Random.Range(_range.x, _range.y));
                renderer.SetPropertyBlock(block);
            }
        }
    }
}
