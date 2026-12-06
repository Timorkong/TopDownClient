using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace TopDown.EditorTools
{
    /// <summary>竖屏工程设置与 Game 视图预览（均为显式菜单，不自动改工程）。</summary>
    public static class MobileSetupTools
    {
        [MenuItem("Tools/Mobile/Set Portrait Player Settings")]
        public static void SetPortraitPlayerSettings()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.defaultScreenWidth = 1080;
            PlayerSettings.defaultScreenHeight = 1920;
            AssetDatabase.SaveAssets();
            Debug.Log("[Mobile] Player Settings 已设为竖屏 1080x1920。");
        }

        private static object GetSizesInstance(Type sizesType)
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            PropertyInfo instanceProperty = sizesType.BaseType != null
                ? sizesType.BaseType.GetProperty("instance", flags)
                : sizesType.GetProperty("instance", flags);
            return instanceProperty != null ? instanceProperty.GetValue(null, null) : null;
        }

        [MenuItem("Tools/Mobile/Preview Portrait Game View")]
        public static void PreviewPortraitGameView()
        {
            try
            {
                Type sizesType = Type.GetType("UnityEditor.GameViewSizes,UnityEditor");
                Type groupEnumType = Type.GetType("UnityEditor.GameViewSizeGroupType,UnityEditor");
                if (sizesType == null || groupEnumType == null) throw new Exception("GameViewSizes 不可用");

                object sizes = GetSizesInstance(sizesType);
                if (sizes == null) throw new Exception("无法获取 GameViewSizes 实例");
                object groupEnum = Enum.Parse(groupEnumType, "Standalone");
                object group = sizesType.GetMethod("GetGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Invoke(sizes, new[] { groupEnum });

                Type groupType = group.GetType();
                MethodInfo getTotal = groupType.GetMethod("GetTotalCount", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo getSize = groupType.GetMethod("GetGameViewSize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                int total = (int)getTotal.Invoke(group, null);
                int index = -1;
                for (int i = 0; i < total; i++)
                {
                    object size = getSize.Invoke(group, new object[] { i });
                    if (size == null) continue;
                    Type sizeType = size.GetType();
                    int width = (int)sizeType.GetProperty("width").GetValue(size);
                    int height = (int)sizeType.GetProperty("height").GetValue(size);
                    if (width == 1080 && height == 1920)
                    {
                        index = i;
                        break;
                    }
                }

                if (index < 0)
                {
                    Type gameViewSizeType = Type.GetType("UnityEditor.GameViewSize,UnityEditor");
                    Type sizeKindType = Type.GetType("UnityEditor.GameViewSizeType,UnityEditor");
                    object fixedResolution = Enum.Parse(sizeKindType, "FixedResolution");
                    object newSize = Activator.CreateInstance(gameViewSizeType, fixedResolution, 1080, 1920, "Portrait 1080x1920");
                    groupType.GetMethod("AddCustomSize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                        .Invoke(group, new[] { newSize });
                    index = (int)getTotal.Invoke(group, null) - 1;
                }

                Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
                EditorWindow gameView = gameViewType != null ? EditorWindow.GetWindow(gameViewType) : null;
                if (gameView == null) throw new Exception("找不到 Game 视图");

                MethodInfo callback = gameViewType.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (callback != null)
                {
                    callback.Invoke(gameView, new object[] { index, null });
                }
                else
                {
                    FieldInfo field = gameViewType.GetField("m_SelectedSizeIndex", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (field == null) throw new Exception("无法设置 Game 视图尺寸");
                    field.SetValue(gameView, index);
                }

                gameView.Repaint();
                Debug.Log("[Mobile] Game 视图已切换到 1080x1920 竖屏预览。");
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Mobile] 自动切换竖屏预览失败：" + exception.Message +
                                 "\n请在 Game 视图左上角手动选择/添加 1080x1920 分辨率。");
            }
        }
    }
}
