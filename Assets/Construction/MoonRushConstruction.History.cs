using System;
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    readonly List<(NoticeKind kind,string message,DateTime time,Texture photo)> messageArchive =
        new List<(NoticeKind,string,DateTime,Texture)>();
    readonly List<GameObject> messageRows = new List<GameObject>();
    int unreadMessages;
    bool confirmClearMessages;
    RectTransform messageHistory;
    ScrollRect messageScroll;
    TextMeshProUGUI messageList,messageBadge,clearMessagesLabel;

    void CreateMessageHistory(Transform canvas)
    {
        var button=Rect("Open message history",canvas,Vector2.one,Vector2.one,new Vector2(-28f,-17f),new Vector2(61f,42f));
        HudButton(button,()=>ShowMessageHistory(!messageHistory.gameObject.activeSelf));
        var letter=Rect("Envelope",button,Middle,Middle,new Vector2(0f,-1f),new Vector2(26f,16f));
        var envelope=Fill(letter,Light);
        Round(envelope);
        envelope.raycastTarget=false;
        for(int side=-1;side<=1;side+=2)
        {
            var flap=Rect("Envelope fold",letter,Middle,Middle,new Vector2(side*5.7f,1.5f),new Vector2(13f,1.6f));
            flap.localRotation=Quaternion.Euler(0f,0f,side*31f);
            Fill(flap,HudTile).raycastTarget=false;
        }
        var counter=Rect("Unread messages",button,Vector2.one,Middle,new Vector2(-1f,-1f),new Vector2(27f,23f));
        var badgeImage=Fill(counter,NoticeRed);
        Round(badgeImage);
        badgeImage.raycastTarget=false;
        messageBadge=Centered(counter,"",12,Panel);
        counter.gameObject.SetActive(false);

        messageHistory=Rect("Message history",canvas,Vector2.one,Vector2.one,new Vector2(-28f,-69f),new Vector2(382f,336f));
        Round(Fill(messageHistory,HudSurface));
        Label(Rect("Messages heading",messageHistory,TopLeft,TopLeft,new Vector2(14f,-12f),new Vector2(290f,34f)),
            "История сообщений",20,Light,FontStyles.Bold);
        var close=Rect("Close messages",messageHistory,Vector2.one,Vector2.one,new Vector2(-11f,-10f),new Vector2(36f,32f));
        HudButton(close,()=>ShowMessageHistory(false));
        Centered(close,"×",22,Light);
        var viewport=Stretch("Message history viewport",messageHistory,14f,58f,14f,55f);
        Fill(viewport,Color.clear);
        viewport.gameObject.AddComponent<RectMask2D>();
        messageScroll=viewport.gameObject.AddComponent<ScrollRect>();
        messageScroll.viewport=viewport;
        messageScroll.vertical=true;
        messageScroll.horizontal=false;
        messageScroll.movementType=ScrollRect.MovementType.Clamped;
        var content=Rect("Messages archive",viewport,TopLeft,TopLeft,Vector2.zero,new Vector2(0f,0f));
        content.anchorMax=Vector2.one;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childControlWidth=true;
        layout.childControlHeight=true;
        layout.childForceExpandHeight=false;
        layout.spacing=10f;
        var empty=Rect("Empty message archive",content,TopLeft,TopLeft,Vector2.zero,Vector2.zero);
        messageList=Label(empty,"Сообщений пока нет",15,Light);
        messageList.alignment=TextAlignmentOptions.TopLeft;
        WrapText(messageList);
        messageScroll.content=content;

        var clear=Rect("Clear messages",messageHistory,new Vector2(1f,0f),new Vector2(1f,0f),new Vector2(-14f,12f),new Vector2(213f,35f));
        HudButton(clear,ClearMessageHistory);
        clearMessagesLabel=Centered(clear,"Очистить историю",14,Light);
        messageHistory.gameObject.SetActive(false);
    }

    void ArchiveNotice(NoticeKind kind,string message,Texture photo=null)
    {
        messageArchive.Add((kind,message,DateTime.Now,photo));
        if(messageHistory!=null && messageHistory.gameObject.activeSelf) RenderMessageHistory();
        else unreadMessages++;
        SyncMessageBadge();
    }

    void SyncMessageBadge()
    {
        if(messageBadge==null) return;
        messageBadge.transform.parent.gameObject.SetActive(unreadMessages>0);
        messageBadge.text=unreadMessages.ToString();
    }

    void ShowMessageHistory(bool visible)
    {
        confirmClearMessages=false;
        clearMessagesLabel.text="Очистить историю";
        messageHistory.gameObject.SetActive(visible);
        if(!visible) return;
        unreadMessages=0;
        SyncMessageBadge();
        RenderMessageHistory();
    }

    void ClearMessageHistory()
    {
        if(messageArchive.Count==0) return;
        if(!confirmClearMessages)
        {
            confirmClearMessages=true;
            clearMessagesLabel.text="Подтвердить очистку";
            return;
        }
        DisposeNoticeImages();
        messageArchive.Clear();
        unreadMessages=0;
        ShowMessageHistory(true);
    }

    void RenderMessageHistory()
    {
        foreach(var row in messageRows)
        {
            row.SetActive(false);
            Destroy(row);
        }
        messageRows.Clear();
        messageList.gameObject.SetActive(messageArchive.Count==0);
        for(int i=messageArchive.Count-1;i>=0;i--)
        {
            var entry=messageArchive[i];
            string label=entry.kind==NoticeKind.Emergency?"Экстренное":
                entry.kind==NoticeKind.Warning?"Предупреждение":"Событие";
            var details=Rect("Archived message",messageScroll.content,TopLeft,TopLeft,Vector2.zero,Vector2.zero);
            var text=Label(details,$"<color=#FF7D89>{label} · {entry.time:HH:mm:ss}</color>\n{entry.message}",15,Light);
            text.alignment=TextAlignmentOptions.TopLeft;
            WrapText(text);
            messageRows.Add(details.gameObject);
            if(entry.photo==null) continue;
            var frame=Rect("Impact photograph",messageScroll.content,TopLeft,TopLeft,Vector2.zero,Vector2.zero);
            frame.gameObject.AddComponent<LayoutElement>().preferredHeight=174f;
            var image=frame.gameObject.AddComponent<RawImage>();
            image.texture=entry.photo;
            image.raycastTarget=false;
            messageRows.Add(frame.gameObject);
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(messageScroll.content);
        messageScroll.StopMovement();
        messageScroll.verticalNormalizedPosition=1f;
    }

    void DisposeNoticeImages()
    {
        foreach(var entry in messageArchive)
            if(entry.photo is RenderTexture shot && shot!=null)
            {
                shot.Release();
                Destroy(shot);
            }
    }

    void ReportLunarImpact(LunarDelivery.CrashReport report,Vector3 point)
    {
        Texture photo=CaptureLunarImpact(point);
        Notify(NoticeKind.Emergency,
            "Связь с ракетой потеряна\nИз-за отсутствия посадочной площадки ракета потерпела крушение на поверхности Луны\n\n"+report.Losses,photo);
    }

    Texture CaptureLunarImpact(Vector3 point)
    {
        if(mapCamera==null) return null;
        var rig=new GameObject("Lunar incident recorder",typeof(Camera));
        Camera capture=rig.GetComponent<Camera>();
        capture.CopyFrom(mapCamera);
        capture.enabled=false;
        capture.targetTexture=null;
        capture.cullingMask=(travelScreen==0?mapCamera.cullingMask:lunarCullingMask)&~(1<<29);
        capture.clearFlags=travelScreen==0?mapCamera.clearFlags:lunarClearFlags;
        capture.backgroundColor=travelScreen==0?mapCamera.backgroundColor:lunarBackground;
        capture.rect=new Rect(0,0,1,1);
        capture.aspect=2f;
        capture.transform.SetPositionAndRotation(mapCamera.transform.position,mapCamera.transform.rotation);
        var inFrame=capture.WorldToViewportPoint(point);
        if(inFrame.z<=0f || inFrame.z>110f || inFrame.x<.20f || inFrame.x>.80f || inFrame.y<.18f || inFrame.y>.78f ||
            capture.orthographic && capture.orthographicSize>49f)
        {
            var aim=point+Vector3.up*2.8f;
            var backward=Vector3.ProjectOnPlane(-mapCamera.transform.forward,Vector3.up).normalized;
            if(backward==Vector3.zero) backward=Vector3.back;
            capture.transform.position=aim+backward*54f+Vector3.up*25f;
            capture.transform.LookAt(aim);
            capture.orthographicSize=32f;
            capture.fieldOfView=49f;
            capture.farClipPlane=Mathf.Max(capture.farClipPlane,200f);
        }
        var shot=new RenderTexture(704,352,24,RenderTextureFormat.ARGB32) { name="Фотография лунной аварии" };
        var request=new UniversalRenderPipeline.SingleCameraRequest { destination=shot };
        bool rendered=RenderPipeline.SupportsRenderRequest(capture,request) && shot.Create();
        if(rendered) RenderPipeline.SubmitRenderRequest(capture,request);
        else Destroy(shot);
        Destroy(rig);
        return rendered?shot:null;
    }
}
