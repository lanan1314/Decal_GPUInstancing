using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using System.IO;

namespace TextureArrayTools
{
    /// <summary>
    /// Texture2DArray创建工具 - 将多个相同尺寸的纹理合并为Texture2DArray
    /// </summary>
    public class Texture2DArrayCreator : EditorWindow
    {
        // ========================================
        // 窗口数据
        // ========================================
        private List<Texture2D> sourceTextures = new List<Texture2D>();
        private Vector2 scrollPosition;
        
        // 输出设置
        private string arrayName = "NewTextureArray";
        private TextureFormat textureFormat = TextureFormat.RGBA32;
        private bool generateMipmaps = true;
        private bool linearTexture = false;
        private FilterMode filterMode = FilterMode.Bilinear;
        private TextureWrapMode wrapMode = TextureWrapMode.Repeat;
        private int anisoLevel = 1;
        
        // 压缩设置
        private bool useCompression = true;
        private TextureCompressionQuality compressionQuality = TextureCompressionQuality.Normal;
        
        // 预览设置
        private bool showPreview = true;
        private int previewIndex = 0;
        private Texture2DArray createdArray;
        
        // UI状态
        private bool showAdvancedSettings = false;
        private string statusMessage = "";
        private MessageType statusType = MessageType.None;
        
        // ========================================
        // 菜单项
        // ========================================
        [MenuItem("Tools/Texture Array/Texture2D Array Creator")]
        public static void ShowWindow()
        {
            var window = GetWindow<Texture2DArrayCreator>("Texture2D Array Creator");
            window.minSize = new Vector2(500, 600);
        }
        
        [MenuItem("Assets/Create/Texture 2D Array from Selection", false, 301)]
        public static void CreateFromSelection()
        {
            var window = GetWindow<Texture2DArrayCreator>("Texture2D Array Creator");
            window.minSize = new Vector2(500, 600);
            
            // 自动添加选中的纹理
            var selectedTextures = Selection.objects
                .Where(obj => obj is Texture2D)
                .Cast<Texture2D>()
                .ToList();
                
            if (selectedTextures.Count > 0)
            {
                window.sourceTextures.Clear();
                window.sourceTextures.AddRange(selectedTextures);
                window.ValidateTextures();
            }
        }
        
        // ========================================
        // GUI绘制
        // ========================================
        private void OnGUI()
        {
            EditorGUILayout.Space(10);
            
            // 标题
            DrawHeader();
            
            EditorGUILayout.Space();
            
            // 主要内容区域
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            
            // 源纹理列表
            DrawTextureList();
            
            EditorGUILayout.Space();
            
            // 输出设置
            DrawOutputSettings();
            
            EditorGUILayout.Space();
            
            // 高级设置
            DrawAdvancedSettings();
            
            EditorGUILayout.Space();
            
            // 创建按钮
            DrawCreateButton();
            
            EditorGUILayout.Space();
            
            // 预览区域
            if (showPreview && createdArray != null)
            {
                DrawPreviewSection();
            }
            
            EditorGUILayout.EndScrollView();
            
            // 状态消息
            DrawStatusMessage();
            
            // 处理拖放
            HandleDragAndDrop();
        }
        
        private void DrawHeader()
        {
            GUIStyle headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter
            };
            
            EditorGUILayout.LabelField("Texture2D Array Creator", headerStyle, GUILayout.Height(25));
            EditorGUILayout.LabelField("将多个相同尺寸的纹理合并为Texture2DArray", EditorStyles.centeredGreyMiniLabel);
            
            // 检测支持
            if (!SystemInfo.supports2DArrayTextures)
            {
                EditorGUILayout.HelpBox("当前平台不支持Texture2DArray！", MessageType.Error);
            }
        }
        
        private void DrawTextureList()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("源纹理列表", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"数量: {sourceTextures.Count}", GUILayout.Width(80));
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(5);
            
            // 快捷按钮
            EditorGUILayout.BeginHorizontal();
            
            if (GUILayout.Button("添加纹理", GUILayout.Width(100)))
            {
                sourceTextures.Add(null);
            }
            
            if (GUILayout.Button("从文件夹导入", GUILayout.Width(100)))
            {
                ImportFromFolder();
            }
            
            if (GUILayout.Button("清空列表", GUILayout.Width(100)))
            {
                if (EditorUtility.DisplayDialog("确认", "是否清空所有纹理？", "确定", "取消"))
                {
                    sourceTextures.Clear();
                    createdArray = null;
                }
            }
            
            if (GUILayout.Button("排序", GUILayout.Width(60)))
            {
                SortTextures();
            }
            
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(5);
            
            // 纹理列表
            if (sourceTextures.Count == 0)
            {
                EditorGUILayout.HelpBox("拖拽纹理到此处或点击'添加纹理'按钮", MessageType.Info);
            }
            else
            {
                // 显示纹理信息
                var firstTexture = sourceTextures.FirstOrDefault(t => t != null);
                if (firstTexture != null)
                {
                    EditorGUILayout.LabelField($"纹理尺寸: {firstTexture.width} x {firstTexture.height}", 
                                              EditorStyles.miniLabel);
                }
                
                // 纹理项列表
                for (int i = 0; i < sourceTextures.Count; i++)
                {
                    EditorGUILayout.BeginHorizontal();
                    
                    EditorGUILayout.LabelField($"[{i}]", GUILayout.Width(30));
                    
                    var newTex = EditorGUILayout.ObjectField(sourceTextures[i], typeof(Texture2D), false, 
                                                            GUILayout.Height(18)) as Texture2D;
                    
                    if (newTex != sourceTextures[i])
                    {
                        sourceTextures[i] = newTex;
                        ValidateTextures();
                    }
                    
                    // 预览按钮
                    if (sourceTextures[i] != null)
                    {
                        if (GUILayout.Button("预览", GUILayout.Width(45)))
                        {
                            Selection.activeObject = sourceTextures[i];
                        }
                    }
                    
                    // 删除按钮
                    if (GUILayout.Button("×", GUILayout.Width(20)))
                    {
                        sourceTextures.RemoveAt(i);
                        ValidateTextures();
                        break;
                    }
                    
                    EditorGUILayout.EndHorizontal();
                    
                    // 验证纹理尺寸
                    if (sourceTextures[i] != null && firstTexture != null)
                    {
                        if (sourceTextures[i].width != firstTexture.width || 
                            sourceTextures[i].height != firstTexture.height)
                        {
                            EditorGUILayout.HelpBox(
                                $"纹理尺寸不匹配！期望: {firstTexture.width}x{firstTexture.height}, " +
                                $"实际: {sourceTextures[i].width}x{sourceTextures[i].height}", 
                                MessageType.Error);
                        }
                    }
                }
            }
            
            EditorGUILayout.EndVertical();
        }
        
        private void DrawOutputSettings()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("输出设置", EditorStyles.boldLabel);
            
            arrayName = EditorGUILayout.TextField("数组名称", arrayName);
            
            textureFormat = (TextureFormat)EditorGUILayout.EnumPopup("纹理格式", textureFormat);
            
            generateMipmaps = EditorGUILayout.Toggle("生成Mipmap", generateMipmaps);
            linearTexture = EditorGUILayout.Toggle("线性纹理", linearTexture);
            
            filterMode = (FilterMode)EditorGUILayout.EnumPopup("过滤模式", filterMode);
            wrapMode = (TextureWrapMode)EditorGUILayout.EnumPopup("包裹模式", wrapMode);
            
            EditorGUILayout.EndVertical();
        }
        
        private void DrawAdvancedSettings()
        {
            showAdvancedSettings = EditorGUILayout.BeginFoldoutHeaderGroup(showAdvancedSettings, "高级设置");
            
            if (showAdvancedSettings)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                anisoLevel = EditorGUILayout.IntSlider("各向异性级别", anisoLevel, 0, 16);
                
                EditorGUILayout.Space();
                
                useCompression = EditorGUILayout.Toggle("使用压缩", useCompression);
                if (useCompression)
                {
                    compressionQuality = (TextureCompressionQuality)EditorGUILayout.EnumPopup(
                        "压缩质量", compressionQuality);
                    
                    // 平台特定压缩建议
                    EditorGUILayout.HelpBox(
                        "建议压缩格式:\n" +
                        "• Android: ETC2 / ASTC\n" +
                        "• iOS: PVRTC / ASTC\n" +
                        "• PC: DXT / BC7",
                        MessageType.Info);
                }
                
                EditorGUILayout.Space();
                
                showPreview = EditorGUILayout.Toggle("显示预览", showPreview);
                
                EditorGUILayout.EndVertical();
            }
            
            EditorGUILayout.EndFoldoutHeaderGroup();
        }
        
        private void DrawCreateButton()
        {
            EditorGUILayout.BeginHorizontal();
            
            GUI.enabled = CanCreateArray();
            
            // 创建按钮
            Color originalColor = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.3f, 0.8f, 0.3f);
            
            if (GUILayout.Button("创建 Texture2D Array", GUILayout.Height(35)))
            {
                CreateTextureArray();
            }
            
            GUI.backgroundColor = originalColor;
            
            // 保存按钮
            GUI.enabled = createdArray != null;
            
            if (GUILayout.Button("保存为资产", GUILayout.Width(120), GUILayout.Height(35)))
            {
                SaveTextureArray();
            }
            
            GUI.enabled = true;
            
            EditorGUILayout.EndHorizontal();
        }
        
        private void DrawPreviewSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("预览", EditorStyles.boldLabel);
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"层 {previewIndex + 1} / {createdArray.depth}");
            
            previewIndex = EditorGUILayout.IntSlider(previewIndex, 0, createdArray.depth - 1);
            EditorGUILayout.EndHorizontal();
            
            // 显示预览（这里简化处理，实际可能需要自定义预览）
            EditorGUILayout.LabelField($"Texture Array: {createdArray.width}x{createdArray.height}x{createdArray.depth}");
            EditorGUILayout.LabelField($"Format: {createdArray.format}");
            EditorGUILayout.LabelField($"Mipmap Count: {createdArray.mipmapCount}");
            
            EditorGUILayout.EndVertical();
        }
        
        private void DrawStatusMessage()
        {
            if (!string.IsNullOrEmpty(statusMessage))
            {
                EditorGUILayout.HelpBox(statusMessage, statusType);
            }
        }
        
        // ========================================
        // 功能实现
        // ========================================
        private void CreateTextureArray()
        {
            try
            {
                // 清理空项
                sourceTextures.RemoveAll(t => t == null);
                
                if (sourceTextures.Count == 0)
                {
                    ShowStatus("没有有效的纹理！", MessageType.Error);
                    return;
                }
                
                // 获取纹理尺寸
                int width = sourceTextures[0].width;
                int height = sourceTextures[0].height;
                
                // 检查所有纹理尺寸是否一致
                foreach (var tex in sourceTextures)
                {
                    if (tex.width != width || tex.height != height)
                    {
                        ShowStatus("所有纹理必须具有相同的尺寸！", MessageType.Error);
                        return;
                    }
                }
                
                // 创建Texture2DArray
                createdArray = new Texture2DArray(
                    width, 
                    height, 
                    sourceTextures.Count,
                    textureFormat, 
                    generateMipmaps, 
                    linearTexture);
                
                // 设置纹理属性
                createdArray.filterMode = filterMode;
                createdArray.wrapMode = wrapMode;
                createdArray.anisoLevel = anisoLevel;
                createdArray.name = arrayName;
                
                // 复制纹理数据
                for (int i = 0; i < sourceTextures.Count; i++)
                {
                    var texture = sourceTextures[i];
                    
                    // 确保纹理可读
                    var readableTexture = GetReadableTexture(texture);
                    
                    // 复制所有mipmap级别
                    if (generateMipmaps)
                    {
                        for (int mip = 0; mip < createdArray.mipmapCount; mip++)
                        {
                            Graphics.CopyTexture(readableTexture, 0, mip, createdArray, i, mip);
                        }
                    }
                    else
                    {
                        Graphics.CopyTexture(readableTexture, 0, 0, createdArray, i, 0);
                    }
                }
                
                // 应用更改
                createdArray.Apply(false);
                
                ShowStatus($"成功创建 Texture2D Array: {width}x{height}x{sourceTextures.Count}", MessageType.Info);
                
                // 重置预览索引
                previewIndex = 0;
            }
            catch (System.Exception e)
            {
                ShowStatus($"创建失败: {e.Message}", MessageType.Error);
                Debug.LogError(e);
            }
        }
        
        private Texture2D GetReadableTexture(Texture2D source)
        {
            // 尝试直接读取
            try
            {
                source.GetPixel(0, 0);
                return source;
            }
            catch
            {
                // 如果不可读，创建可读副本
                return CreateReadableCopy(source);
            }
        }
        
        private Texture2D CreateReadableCopy(Texture2D source)
        {
            // 创建临时RenderTexture
            RenderTexture tmp = RenderTexture.GetTemporary(
                source.width,
                source.height,
                0,
                RenderTextureFormat.Default,
                linearTexture ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            
            // 将源纹理渲染到RenderTexture
            Graphics.Blit(source, tmp);
            
            // 保存当前的RenderTexture
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = tmp;
            
            // 创建新的可读纹理
            Texture2D readable = new Texture2D(source.width, source.height, source.format, generateMipmaps, linearTexture);
            readable.ReadPixels(new Rect(0, 0, tmp.width, tmp.height), 0, 0);
            readable.Apply();
            
            // 恢复RenderTexture
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(tmp);
            
            return readable;
        }
        
        private void SaveTextureArray()
        {
            if (createdArray == null)
            {
                ShowStatus("没有可保存的Texture Array！", MessageType.Error);
                return;
            }
            
            string path = EditorUtility.SaveFilePanelInProject(
                "保存 Texture2D Array",
                arrayName + ".asset",
                "asset",
                "选择保存位置");
            
            if (!string.IsNullOrEmpty(path))
            {
                AssetDatabase.CreateAsset(createdArray, path);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                
                ShowStatus($"已保存到: {path}", MessageType.Info);
                
                // 选中创建的资产
                Selection.activeObject = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
            }
        }
        
        private void ImportFromFolder()
        {
            string folderPath = EditorUtility.OpenFolderPanel("选择纹理文件夹", "Assets", "");
            
            if (string.IsNullOrEmpty(folderPath))
                return;
            
            // 转换为相对路径
            if (folderPath.StartsWith(Application.dataPath))
            {
                folderPath = "Assets" + folderPath.Substring(Application.dataPath.Length);
            }
            
            // 查找所有纹理
            string[] guids = AssetDatabase.FindAssets("t:texture2D", new[] { folderPath });
            
            if (guids.Length == 0)
            {
                ShowStatus("所选文件夹中没有找到纹理！", MessageType.Warning);
                return;
            }
            
            sourceTextures.Clear();
            
            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                
                if (texture != null)
                {
                    sourceTextures.Add(texture);
                }
            }
            
            ValidateTextures();
            ShowStatus($"已导入 {sourceTextures.Count} 个纹理", MessageType.Info);
        }
        
        private void SortTextures()
        {
            sourceTextures = sourceTextures
                .Where(t => t != null)
                .OrderBy(t => t.name)
                .ToList();
        }
        
        private void ValidateTextures()
        {
            if (sourceTextures.Count == 0 || sourceTextures.All(t => t == null))
                return;
            
            var validTextures = sourceTextures.Where(t => t != null).ToList();
            if (validTextures.Count == 0)
                return;
            
            int width = validTextures[0].width;
            int height = validTextures[0].height;
            
            bool hasInconsistentSizes = validTextures.Any(t => t.width != width || t.height != height);
            
            if (hasInconsistentSizes)
            {
                ShowStatus("警告：存在不同尺寸的纹理！", MessageType.Warning);
            }
            else
            {
                ShowStatus($"所有纹理尺寸一致: {width}x{height}", MessageType.None);
            }
        }
        
        private bool CanCreateArray()
        {
            if (sourceTextures.Count == 0)
                return false;
            
            var validTextures = sourceTextures.Where(t => t != null).ToList();
            if (validTextures.Count == 0)
                return false;
            
            // 检查尺寸一致性
            int width = validTextures[0].width;
            int height = validTextures[0].height;
            
            return validTextures.All(t => t.width == width && t.height == height);
        }
        
        private void ShowStatus(string message, MessageType type)
        {
            statusMessage = message;
            statusType = type;
            
            if (type == MessageType.Error)
            {
                Debug.LogError(message);
            }
            else if (type == MessageType.Warning)
            {
                Debug.LogWarning(message);
            }
            else
            {
                Debug.Log(message);
            }
            
            // 3秒后清除消息
            EditorApplication.delayCall += () =>
            {
                EditorApplication.delayCall += () =>
                {
                    EditorApplication.delayCall += () =>
                    {
                        statusMessage = "";
                        Repaint();
                    };
                };
            };
        }
        
        // ========================================
        // 拖放处理
        // ========================================
        private void HandleDragAndDrop()
        {
            Event evt = Event.current;
            
            switch (evt.type)
            {
                case EventType.DragUpdated:
                case EventType.DragPerform:
                    
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        
                        foreach (Object obj in DragAndDrop.objectReferences)
                        {
                            if (obj is Texture2D tex)
                            {
                                if (!sourceTextures.Contains(tex))
                                {
                                    sourceTextures.Add(tex);
                                }
                            }
                        }
                        
                        ValidateTextures();
                        Repaint();
                    }
                    
                    Event.current.Use();
                    break;
            }
        }
    }
    
    // ========================================
    // 批处理工具
    // ========================================
    public static class Texture2DArrayBatchProcessor
    {
        [MenuItem("Assets/Batch Create Texture Arrays", false, 302)]
        public static void BatchCreateArrays()
        {
            var window = EditorWindow.GetWindow<BatchTextureArrayWindow>("Batch Array Creator");
            window.minSize = new Vector2(400, 300);
        }
    }
    
    public class BatchTextureArrayWindow : EditorWindow
    {
        private int texturesPerArray = 8;
        private string prefix = "TextureArray_";
        private bool autoGroup = true;
        
        private void OnGUI()
        {
            EditorGUILayout.LabelField("批量创建 Texture Arrays", EditorStyles.boldLabel);
            EditorGUILayout.Space();
            
            texturesPerArray = EditorGUILayout.IntField("每个Array的纹理数", texturesPerArray);
            prefix = EditorGUILayout.TextField("文件名前缀", prefix);
            autoGroup = EditorGUILayout.Toggle("自动分组", autoGroup);
            
            EditorGUILayout.Space();
            
            if (GUILayout.Button("开始批处理", GUILayout.Height(30)))
            {
                ProcessBatch();
            }
        }
        
        private void ProcessBatch()
        {
            var selectedTextures = Selection.objects
                .Where(obj => obj is Texture2D)
                .Cast<Texture2D>()
                .OrderBy(t => t.name)
                .ToList();
            
            if (selectedTextures.Count == 0)
            {
                EditorUtility.DisplayDialog("错误", "请选择要处理的纹理", "确定");
                return;
            }
            
            // 按尺寸分组
            var groups = selectedTextures
                .GroupBy(t => new { t.width, t.height })
                .ToList();
            
            int arrayCount = 0;
            
            foreach (var sizeGroup in groups)
            {
                var texturesInGroup = sizeGroup.ToList();
                int groupArrayCount = Mathf.CeilToInt((float)texturesInGroup.Count / texturesPerArray);
                
                for (int i = 0; i < groupArrayCount; i++)
                {
                    var batch = texturesInGroup
                        .Skip(i * texturesPerArray)
                        .Take(texturesPerArray)
                        .ToList();
                    
                    CreateArrayFromBatch(batch, $"{prefix}{sizeGroup.Key.width}x{sizeGroup.Key.height}_{i}");
                    arrayCount++;
                }
            }
            
            EditorUtility.DisplayDialog("完成", $"已创建 {arrayCount} 个 Texture Arrays", "确定");
            AssetDatabase.Refresh();
        }
        
        private void CreateArrayFromBatch(List<Texture2D> textures, string name)
        {
            if (textures.Count == 0) return;
            
            var array = new Texture2DArray(
                textures[0].width,
                textures[0].height,
                textures.Count,
                textures[0].format,
                true,
                false);
            
            for (int i = 0; i < textures.Count; i++)
            {
                Graphics.CopyTexture(textures[i], 0, 0, array, i, 0);
            }
            
            array.Apply(false);
            
            string path = $"Assets/{name}.asset";
            AssetDatabase.CreateAsset(array, AssetDatabase.GenerateUniqueAssetPath(path));
        }
    }
}