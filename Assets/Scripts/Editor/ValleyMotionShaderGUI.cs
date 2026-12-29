using UnityEditor;
using UnityEngine;

namespace Editor
{
    public sealed class ValleyMotionShaderGUI : ShaderGUI
    {
        static string Section(string property) => property switch
        {
            "_Speed" => "Движение",
            "_SmokeDensity" => "Дым · форма и ветер",
            "_StackAX" => "Дым · левая труба",
            "_StackBX" => "Дым · правая труба",
            "_SunX" => "Закат и солнце",
            "_NearSpeed" => "Облака · ближние",
            "_FarSpeed" => "Облака · дальние",
            "_ValleyOffset" => "Долина",
            "_PineOffset" => "Передний план · сосны",
            "_RailOffset" => "Мост и рельсы",
            "_CloudKey" => "Маски и вырезание фона",
            "_MainTex" => "Текстуры · замена исходников",
            _ => null
        };

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            if (GUILayout.Button("Открыть Loading Screen Preview"))
                LoadingScreenPreviewWindow.Open();

            bool expanded = true;
            foreach (var property in properties)
            {
                var section = Section(property.name);
                if (section != null)
                {
                    EditorGUILayout.Space(4);
                    string key = "ValleyMotion." + property.name;
                    bool current = SessionState.GetBool(key, property.name == "_Speed");
                    expanded = EditorGUILayout.Foldout(current, section, true, EditorStyles.foldoutHeader);
                    if (current != expanded) SessionState.SetBool(key, expanded);
                    if (expanded && property.name == "_MainTex")
                        EditorGUILayout.HelpBox("Пустой слот использует исходную текстуру из UI/Loading.", MessageType.Info);
                    if (expanded && property.name == "_SmokeDensity")
                        EditorGUILayout.HelpBox("Положительный ветер направлен влево. Отрицательный — вправо.", MessageType.None);
                    if (expanded && property.name == "_SunX")
                        EditorGUILayout.HelpBox("Солнце нарисовано на небе. Смещение и масштаб меняют весь слой.", MessageType.None);
                }
                if (expanded) editor.ShaderProperty(property, property.displayName);
            }
        }
    }
}
