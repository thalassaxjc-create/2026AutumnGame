using System;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class DialoguePanelV2 : MonoBehaviour
{
    Text body,hint; RawImage portrait;Button[] choices=new Button[8];
    string fallback;
    ScrollRect scroll;
    RectTransform viewport;
    public void Build(Image panel, Text existing)
    {
        panel.rectTransform.anchorMin=new Vector2(.702f,.12f);panel.rectTransform.anchorMax=new Vector2(.965f,1);
        panel.color=new Color32(45,40,36,225);
        body=existing;body.alignment=TextAnchor.UpperLeft;body.fontSize=25;
        body.rectTransform.anchorMin=new Vector2(.055f,.22f);body.rectTransform.anchorMax=new Vector2(.945f,.57f);
        body.rectTransform.offsetMin=body.rectTransform.offsetMax=Vector2.zero;
        body.resizeTextForBestFit=false;
        var area=WorkshopStoryUI.Panel(panel.transform,"台词滚动区域",new Rect(.055f,.22f,.89f,.35f),Color.clear,true);
        viewport=area.rectTransform;area.gameObject.AddComponent<RectMask2D>();
        body.transform.SetParent(viewport,false);body.rectTransform.anchorMin=new Vector2(0,1);body.rectTransform.anchorMax=Vector2.one;body.rectTransform.pivot=new Vector2(0,1);
        body.rectTransform.anchoredPosition=Vector2.zero;body.rectTransform.sizeDelta=Vector2.zero;
        scroll=area.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=body.rectTransform;scroll.horizontal=false;scroll.vertical=true;scroll.scrollSensitivity=32;

        portrait=WorkshopHudV2.Art(panel.transform,"头像背景",new Rect(.055f,.60f,.89f,.37f));
        hint=WorkshopStoryUI.Label(panel.transform,"推进提示","",new Rect(.055f,.13f,.89f,.07f),22,body.color,TextAnchor.LowerRight);
        for(int i=0;i<choices.Length;i++){
            var button=WorkshopStoryUI.Button(panel.transform,"剧情选项 "+i,"",new Rect(.065f,.49f-i*.065f,.87f,.06f),Color.clear,23,()=>{});
            var label=button.GetComponentInChildren<Text>();label.alignment=TextAnchor.MiddleLeft;label.color=Color.white;
            button.targetGraphic=label;var colors=button.colors;colors.normalColor=colors.selectedColor=Color.white;
            colors.highlightedColor=colors.pressedColor=new Color32(247,85,35,255);button.colors=colors;
            choices[i]=button;button.gameObject.SetActive(false);
        }
    }
    public void ResetSpeaker(string value)=>fallback=value;
    public void Display(string[] lines,int index,bool selecting,string[] options,int selected,string closeHint,Action<int> choose)
    {
        foreach(var b in choices)b.gameObject.SetActive(false);
        string current=lines[Mathf.Clamp(index,0,lines.Length-1)];
        string speaker=Speaker(current);
        var text=new StringBuilder();int start=index;
        while(start>0 && Speaker(lines[start-1])==speaker)start--;
        for(int i=start;i<=index;i++){if(text.Length>0)text.Append("\n\n");text.Append(Format(lines[i]));}
        body.text=selecting?"":text.ToString();
        Canvas.ForceUpdateCanvases();body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(viewport.rect.height,body.preferredHeight));scroll.verticalNormalizedPosition=0;

        string asset=speaker switch{"村口大爷"=>"大爷头像","舅舅" or "舅爷"=>"舅舅头像","小皮"=>"小皮头像","七坨"=>"七坨头像","主角" or "主人公" or "我"=>"主角头像",_=>null};
        if(selecting)asset="主角头像";
        portrait.texture=asset!=null?Resources.Load<Texture2D>("Hud2/"+asset):null;
        portrait.color=portrait.texture!=null?Color.white:new Color(.72f,.88f,.95f);
        hint.text=selecting?"W/S 或方向键选择，E / Enter 确认":closeHint;
        if(selecting)for(int i=0;i<Mathf.Min(options.Length,choices.Length);i++){
            int choice=i;var b=choices[i];b.gameObject.SetActive(true);b.GetComponentInChildren<Text>().text=$"{(i==selected?"▶ ":"")}[{i+1}] {options[i]}";
            b.onClick.RemoveAllListeners();b.onClick.AddListener(()=>choose(choice));
        }
    }
    string Speaker(string line){int n=line.IndexOf('：');return n>=0&&n<12?line.Substring(0,n):fallback=="小白"?"七坨":fallback;}
    static string Format(string line){foreach(string name in new[]{"主角：","主人公：","我："})if(line.StartsWith(name))return line.Substring(name.Length-1);return line;}
}
