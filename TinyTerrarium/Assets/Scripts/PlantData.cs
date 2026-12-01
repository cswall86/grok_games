using UnityEngine;

// One plant variety. Create assets with Assets > Create > Tiny Terrarium > Plant.
[CreateAssetMenu(fileName = "Plant", menuName = "Tiny Terrarium/Plant", order = 0)]
public class PlantData : ScriptableObject
{
    public string displayName = "Plant";
    public string id = "plant";

    [Min(1)] public int growthStageCount = 3;
    [Min(0f)] public float secondsPerStage = 60f;

    // 0 is bone dry, 1 is saturated. Growth stays happy inside this range.
    [Range(0f, 1f)] public float minComfyHumidity = 0.4f;
    [Range(0f, 1f)] public float maxComfyHumidity = 0.7f;

    public GameObject placeholderPrefab;
    public Mesh placeholderMesh;
}
