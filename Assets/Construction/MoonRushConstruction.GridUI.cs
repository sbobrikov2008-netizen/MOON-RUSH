using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    enum NoticeKind { Emergency, Warning, Positive, Information }
    static readonly Color NoticeRed=new Color32(255,125,137,255);
    static readonly Color NoticeYellow=new Color32(255,202,115,255);

    sealed class NoticeRow
    {
        internal RectTransform Rect;
        internal CanvasGroup Fade;
        internal TextMeshProUGUI Text, Icon;
        internal Image AccentBar;
        internal string Message;
        internal float Started;
    }

    readonly NoticeRow[] noticeRows=new NoticeRow[3];
    readonly Queue<(NoticeKind kind,string message)> emergencyNotices=new Queue<(NoticeKind,string)>();

    readonly Dictionary<BuildingInstance,BuildingPowerStatus> observedPower=new Dictionary<BuildingInstance,BuildingPowerStatus>();
    readonly List<BuildingInstance> removedPowerSites=new List<BuildingInstance>();
    readonly List<string> newlyShed=new List<string>(), brokenGrid=new List<string>();
    void CreateColonyHud(Transform canvas)
    {
        Vector2 topCenter=new Vector2(.5f,1f);
        for(int i=0;i<noticeRows.Length;i++)
        {
            var rect=Rect("Colony event",canvas,topCenter,topCenter,new Vector2(0f,-19f),new Vector2(640f,60f));
            var surface=Fill(rect,HudSurface);
            Round(surface);
            surface.raycastTarget=false;
            var fade=rect.gameObject.AddComponent<CanvasGroup>();
            fade.blocksRaycasts=false;
            var rail=Fill(Stretch("Event accent",rect,5f,7f,626f,7f),Accent);
            rail.raycastTarget=false;
            Round(rail);
            var icon=Label(Rect("Event icon",rect,new Vector2(0f,.5f),new Vector2(0f,.5f),
                new Vector2(17f,0f),new Vector2(29f,30f)),"!",21,Light,FontStyles.Bold);
            icon.alignment=TextAlignmentOptions.Center;
            var caption=Label(Stretch("Event message",rect,54f,12f,16f,12f),"",16,Light);
            caption.alignment=TextAlignmentOptions.TopLeft;
            WrapText(caption);
            caption.overflowMode=TextOverflowModes.Overflow;
            noticeRows[i]=new NoticeRow{Rect=rect,Fade=fade,Text=caption,Icon=icon,AccentBar=rail};
            rect.gameObject.SetActive(false);
        }
        CreateBuildingActions(canvas);
    }

    void UpdatePowerSnapshot(ColonyPowerNetwork.Balance balance)
    {
        colonyPowerGeneration=balance.Generation;
        colonyPowerDemand=balance.Demand;
    }

    static string PowerStatusText(BuildingInstance building)
    {
        switch(building.PowerStatus)
        {
            case BuildingPowerStatus.Powered:
                return building.RecentlyRestored?"<color=#80EBB1>● Электропитание восстановлено</color>":
                    "<color=#80EBB1>● Электропитание подключено</color>";
            case BuildingPowerStatus.Unpowered:
                return "<color=#FF7D89>● Отключено из-за нехватки электричества</color>";
            case BuildingPowerStatus.SwitchedOff:
                return "<color=#FFCA73>● Подача электричества отключена вручную</color>";
            default:
                return "<color=#FFCA73>● Не подключено к электросети</color>";
        }
    }

    void SyncGridWarnings(ColonyPowerNetwork.Balance balance)
    {
        var restoredPower=new List<string>();
        newlyShed.Clear(); brokenGrid.Clear(); removedPowerSites.Clear();
        foreach(var item in observedPower)
            if(item.Key==null || !item.Key.isActiveAndEnabled) removedPowerSites.Add(item.Key);
        foreach(var site in removedPowerSites) observedPower.Remove(site);
        foreach(var site in placed)
        {
            if(site==null || !site.isActiveAndEnabled || site.Kind is BuildingKind.LandingPad or BuildingKind.UnitedStatesFlag) continue;
            bool wasWorking=observedPower.TryGetValue(site,out var old) && old==BuildingPowerStatus.Powered;
            var state=site.PowerStatus;
            if(state==BuildingPowerStatus.Powered && observedPower.ContainsKey(site) && old!=state)
                restoredPower.Add(site.Definition.title);
            observedPower[site]=state;
            if(!wasWorking || state==BuildingPowerStatus.Powered) continue;
            if(state==BuildingPowerStatus.Unpowered) newlyShed.Add(site.Definition.title);
            else if(state==BuildingPowerStatus.Disconnected) brokenGrid.Add(site.Definition.title);

        }
        var clauses=new List<string>(3);
        if(newlyShed.Count>0) clauses.Add("Недостаточно электроэнергии. Отключены: "+FormatSites(newlyShed));
        if(brokenGrid.Count>0) clauses.Add("Разрыв электросети. Отключены: "+FormatSites(brokenGrid));

        if(clauses.Count>0) Notify(NoticeKind.Emergency,string.Join("\n",clauses));
        if(restoredPower.Count>0)
            Notify(NoticeKind.Positive,"Электроснабжение восстановлено: "+FormatSites(restoredPower));
    }

    static string FormatSites(List<string> names)
    {
        var counts=new Dictionary<string,int>();
        foreach(string name in names)
            counts[name]=counts.TryGetValue(name,out int count)?count+1:1;
        var labels=new List<string>(counts.Count);
        foreach(var item in counts)
            labels.Add(item.Key+(item.Value>1?$" ×{item.Value}":""));
        return string.Join(", ",labels);
    }

    void Notify(NoticeKind kind,string message)
    {
        foreach(var row in noticeRows)
            if(row?.Message==message) return;
        if(!emergencyNotices.Contains((kind,message))) emergencyNotices.Enqueue((kind,message));
    }

    void ReportImportantEvent(NoticeKind kind,string message)
    {
        ArchiveNotice(kind,message);
        Notify(kind,message);
    }

    void TickHud()
    {

        if(panel.gameObject.activeSelf)
        {
            catalogFade.alpha=Mathf.MoveTowards(catalogFade.alpha,catalogOpen?1f:0f,Time.unscaledDeltaTime*6.8f);
            panel.anchoredPosition=new Vector2(0f,96f-15f*(1f-catalogFade.alpha));
            if(!catalogOpen && catalogFade.alpha<=0f) panel.gameObject.SetActive(false);
        }
        float time=Time.unscaledTime;
        foreach(NoticeRow row in noticeRows)
        {
            if(row.Message!=null && time-row.Started>=5.9f)
            {
                row.Message=null;
                row.Rect.gameObject.SetActive(false);
            }
            if(row.Message==null && emergencyNotices.Count>0)
            {
                var (kind,message)=emergencyNotices.Dequeue();
                var (sender,body)=NoticeContent(message);
                row.Message=message;
                row.Text.text=$"<b>{sender}</b>\n{body.Trim()}";
                float textWidth=640f-54f-16f-row.Text.margin.x-row.Text.margin.z;
                float height=row.Text.GetPreferredValues(row.Text.text,textWidth,float.PositiveInfinity).y;
                row.Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(60f,Mathf.Ceil(height)+28f));
                row.Started=time;
                row.Icon.text=kind==NoticeKind.Positive?"+":"!";
                row.Icon.color=row.AccentBar.color=kind==NoticeKind.Emergency?NoticeRed:kind==NoticeKind.Positive?new Color32(128,235,177,255):NoticeYellow;
                row.Rect.gameObject.SetActive(true);
            }
        }
        float offset=19f;
        foreach(NoticeRow row in noticeRows)
        {
            if(row.Message==null) continue;
            float age=time-row.Started;
            float enter=Mathf.Clamp01(age/.22f);
            row.Fade.alpha=enter*Mathf.Clamp01((5.9f-age)/.7f);
            row.Rect.anchoredPosition=new Vector2(0f,-offset+8f*(1f-enter));
            offset+=row.Rect.rect.height+6f;
        }
    }
}
