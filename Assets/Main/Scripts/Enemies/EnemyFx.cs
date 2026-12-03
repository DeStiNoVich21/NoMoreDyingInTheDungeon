using UnityEngine;

namespace Game.Enemies
{
    public static class EnemyFx
    {
        public static Material CreateMaterial(Color color)
        {
            Shader shader = Shader.Find("Sprites/Default");
            return new Material(shader) { color = color };
        }

        public static GameObject CreateSphere(string name, Transform parent, Vector3 localPosition, float diameter, Color color)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = name;
            Object.Destroy(sphere.GetComponent<Collider>());
            if (parent) sphere.transform.SetParent(parent, false);
            sphere.transform.localPosition = localPosition;
            sphere.transform.localScale = Vector3.one * diameter;
            sphere.GetComponent<MeshRenderer>().sharedMaterial = CreateMaterial(color);
            return sphere;
        }

        public static LineRenderer CreateLine(string name, Transform parent, Color color, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = width;
            line.numCapVertices = 4;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = CreateMaterial(Color.white);
            line.startColor = color;
            line.endColor = color;
            return line;
        }
    }
}
