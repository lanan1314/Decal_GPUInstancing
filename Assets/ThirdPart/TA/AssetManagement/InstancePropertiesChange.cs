using UnityEngine;

[ExecuteAlways]
public class InstancePropertiesChange : MonoBehaviour
{
    // 在面板上设置你想要的颜色/进度
    public Color Color = Color.white;
    [Range(0, 1)] public float SimulationFactor = 0.5f;
    [Range(0, 1)]public int texIndex = 0;

    private MaterialPropertyBlock _propBlock;
    private Renderer _renderer;

    void Start()
    {
        _propBlock = new MaterialPropertyBlock();
        _renderer = GetComponent<Renderer>();
        UpdateProperty();
    }

    // 也可以在 Update 中调用，以便在运行时动态调节
    void Update()
    {
        UpdateProperty();
    }

    void UpdateProperty()
    {
        // 1. 获取当前的 PropertyBlock
        _renderer.GetPropertyBlock(_propBlock);

        // 2. 设置属性 (注意：名字必须和 Shader 里的变量名一致)
        // 你的 Shader 里定义的是 _Color 和 _Progress
        _propBlock.SetColor("_Color", Color);
        _propBlock.SetFloat("_Progress", SimulationFactor);
        _propBlock.SetInt("_texIndex", texIndex);

        // 3. 将 PropertyBlock 应用回 Renderer
        _renderer.SetPropertyBlock(_propBlock);
    }
}
