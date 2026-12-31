using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 手冊「流派」章節的一段。流派名稱和動作規則直接讀 <see cref="SkillArchetypes"/>、
/// <see cref="StyleActions.Rule"/>，改規則不用改手冊。style 選 None 是開頭那句開放條件。
/// </summary>
public class TutorialStyleEntry : MonoBehaviour
{
    [SerializeField] private SkillArchetype _style;
    [Tooltip("流派名稱；開頭那句可以留空")]
    [SerializeField] private Text _title;
    [SerializeField] private Text _body;
    [Tooltip("怎麼玩（一句話）")]
    [SerializeField, TextArea(2, 4)] private string _howTo;

    private void OnEnable()
    {
        if (_style == SkillArchetype.None)
        {
            _body.text = "同一流派的技能上場 " + StyleActions.Required + " 個，就開放它的流派動作。";
            return;
        }

        _title.text = SkillArchetypes.DisplayName(_style);
        _body.text = _howTo + "\n<color=#741A1A>動作：</color>" + StyleActions.Rule(_style);
    }
}
