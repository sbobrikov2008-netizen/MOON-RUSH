using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    readonly List<(NoticeKind kind,string sender,string message)> messageArchive =
        new List<(NoticeKind,string,string)>();
    int unreadMessages;
    bool confirmClearMessages;
    RectTransform messageHistory;
    ScrollRect messageScroll;
    const float HistoryWidth=574f, MessageGap=8f;
    readonly List<(RectTransform root,float height)> messageCards=new List<(RectTransform,float)>();
    TextMeshProUGUI emptyHistory,messageBadge,clearMessagesLabel;

    RectTransform messageButton;

    void PositionMessageHistory()
    {
        var anchor=TopLeft;
        messageButton.anchorMin=messageButton.anchorMax=messageButton.pivot=anchor;
        messageButton.anchoredPosition=new Vector2(24f,-64f);
        messageHistory.anchorMin=messageHistory.anchorMax=messageHistory.pivot=anchor;
        messageHistory.anchoredPosition=new Vector2(24f,-115f);
    }

    void CreateMessageHistory(Transform canvas)
    {
        var button=messageButton=Rect("Open message history",canvas,Vector2.one,Vector2.one,new Vector2(-28f,-17f),new Vector2(61f,42f));
        HudButton(button,()=>ShowMessageHistory(!messageHistory.gameObject.activeSelf));
        var bubble=Rect("Message bubble",button,Middle,Middle,new Vector2(0f,1f),new Vector2(29f,20f));
        var silhouette=Fill(bubble,UiMint);
        Round(silhouette);
        silhouette.raycastTarget=false;
        var inside=Fill(Stretch("Message bubble interior",bubble,2,2,2,2),HudTile);
        Round(inside);
        inside.raycastTarget=false;
        var tail=Rect("Message tail",bubble,Middle,Middle,new Vector2(-8f,-8f),new Vector2(7f,7f));
        tail.localRotation=Quaternion.Euler(0f,0f,45f);
        Fill(tail,UiMint).raycastTarget=false;
        for(int i=0;i<3;i++)
        {
            var line=Rect("Message line",bubble,Middle,Middle,new Vector2(i==2?-2f:0f,4f-i*4f),
                new Vector2(i==2?10f:14f,1.5f));
            Fill(line,UiMint).raycastTarget=false;
        }
        var counter=Rect("Unread messages",button,Vector2.one,Middle,new Vector2(-1f,-1f),new Vector2(27f,23f));
        var badgeImage=Fill(counter,NoticeRed);
        Round(badgeImage);
        badgeImage.raycastTarget=false;
        messageBadge=Centered(counter,"",12,Panel);
        counter.gameObject.SetActive(false);

        messageHistory=Rect("Message history",canvas,Vector2.one,Vector2.one,new Vector2(-28f,-69f),new Vector2(HistoryWidth,538f));
        Round(Fill(messageHistory,HudSurface));
        Label(Rect("Messages heading",messageHistory,TopLeft,TopLeft,new Vector2(14f,-12f),new Vector2(290f,34f)),
            "История сообщений",20,Light,FontStyles.Bold);
        var close=Rect("Close messages",messageHistory,Vector2.one,Vector2.one,new Vector2(-11f,-10f),new Vector2(36f,32f));
        HudButton(close,()=>ShowMessageHistory(false));
        Centered(close,"×",22,Light);
        var viewport=Stretch("Message history viewport",messageHistory,14f,58f,25f,55f);
        Fill(viewport,Color.clear);
        viewport.gameObject.AddComponent<RectMask2D>();
        messageScroll=viewport.gameObject.AddComponent<ScrollRect>();
        messageScroll.viewport=viewport;
        messageScroll.vertical=true;
        messageScroll.horizontal=false;
        messageScroll.movementType=ScrollRect.MovementType.Clamped;
        var content=Rect("Messages archive",viewport,TopLeft,TopLeft,Vector2.zero,new Vector2(0f,0f));
        content.anchorMax=Vector2.one;
        emptyHistory=Label(Stretch("Empty history",content,9f,0f,9f,0f),"Сообщений пока нет",15,Light);
        messageScroll.content=content;
        var track=Stretch("Message scrollbar",messageHistory,HistoryWidth-21f,58f,13f,55f);
        Round(Fill(track,HudTile));
        var thumb=Stretch("Message scroll handle",track,0f,0f,0f,0f);
        var scrollbar=track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction=Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect=thumb;
        var handle=Fill(thumb,Accent);
        Round(handle);
        scrollbar.targetGraphic=handle;
        messageScroll.verticalScrollbar=scrollbar;

        var clear=Rect("Clear messages",messageHistory,new Vector2(1f,0f),new Vector2(1f,0f),new Vector2(-14f,12f),new Vector2(213f,35f));
        HudButton(clear,ClearMessageHistory);
        clearMessagesLabel=Centered(clear,"Очистить историю",14,Light);
        PositionMessageHistory();
        messageHistory.gameObject.SetActive(false);
    }

    static (string sender,string body) NoticeContent(string message)
    {
        string sender="Центр управления полётами";
        int firstBreak=message.IndexOf('\n');
        if(firstBreak>0)
        {
            string heading=message.Substring(0,firstBreak);
            if(heading is "Центр управления полётами" or "Главный инженер" or "Служба снабжения" or "Научный отдел" or "Научная группа")
            {
                sender=heading;
                message=message.Substring(firstBreak+1);
            }
        }
        return (sender,message);
    }

    void ArchiveNotice(NoticeKind kind,string message)
    {
        var (sender,body)=NoticeContent(message);
        messageArchive.Add((kind,sender,body));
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
        RenderMessageHistory(true);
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
        foreach(var card in messageCards)
        {
            card.root.gameObject.SetActive(false);
            Destroy(card.root.gameObject);
        }
        messageCards.Clear();
        messageArchive.Clear();
        unreadMessages=0;
        ShowMessageHistory(true);
    }

    void DeleteMessage(RectTransform card)
    {
        int index=messageCards.FindIndex(entry=>entry.root==card);
        if(index<0) return;
        if(index>=messageArchive.Count-unreadMessages) unreadMessages--;
        messageArchive.RemoveAt(index);
        messageCards.RemoveAt(index);
        card.gameObject.SetActive(false);
        Destroy(card.gameObject);
        RenderMessageHistory();
        SyncMessageBadge();
    }

    void RenderMessageHistory(bool scrollToTop=false)
    {
        RectTransform content=messageScroll.content;
        float oldHeight=content.rect.height;
        float oldOffset=content.anchoredPosition.y;
        Rect viewport=messageScroll.viewport.rect;
        for(int i=messageCards.Count;i<messageArchive.Count;i++)
        {
            var entry=messageArchive[i];
            Color color=entry.kind switch
            {
                NoticeKind.Emergency=>NoticeRed,
                NoticeKind.Warning=>NoticeYellow,
                NoticeKind.Positive=>new Color32(139,227,177,255),
                _=>Color.white
            };
            var card=Rect("Message card",content,TopLeft,TopLeft,Vector2.zero,Vector2.zero);
            card.anchorMax=Vector2.one;
            Round(Fill(card,Color.Lerp(HudTile,color,.64f)));
            var surface=Fill(Stretch("Message surface",card,1.5f,1.5f,1.5f,1.5f),HudTile);
            Round(surface);
            surface.raycastTarget=false;
            var marker=Fill(Rect("Message severity",card,TopLeft,Middle,new Vector2(18f,-15f),new Vector2(8f,8f)),color);
            Round(marker);
            marker.raycastTarget=false;
            Label(Stretch("Sender",card,32f,0f,43f,6f),entry.sender,15,color,FontStyles.Bold)
                .alignment=TextAlignmentOptions.TopLeft;
            var body=Label(Stretch("Message",card,12f,8f,12f,30f),entry.message,15,Color.white);
            body.alignment=TextAlignmentOptions.TopLeft;
            WrapText(body);
            body.overflowMode=TextOverflowModes.Overflow;
            float width=Mathf.Max(1f,viewport.width-24f-body.margin.x-body.margin.z);
            float cardHeight=Mathf.Ceil(body.GetPreferredValues(entry.message,width,float.PositiveInfinity).y)+40f;
            card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,cardHeight);
            var delete=Rect("Delete message",card,Vector2.one,Vector2.one,new Vector2(-7f,-4f),new Vector2(30f,26f));
            HudButton(delete,()=>DeleteMessage(card));
            var bin=Fill(Rect("Bin",delete,Middle,Middle,new Vector2(0f,-2f),new Vector2(10f,9f)),Light);
            var lid=Fill(Rect("Lid",delete,Middle,Middle,new Vector2(0f,4f),new Vector2(13f,2f)),Light);
            var grip=Fill(Rect("Handle",delete,Middle,Middle,new Vector2(0f,6f),new Vector2(5f,2f)),Light);
            bin.raycastTarget=lid.raycastTarget=grip.raycastTarget=false;
            messageCards.Add((card,cardHeight));
        }
        emptyHistory.gameObject.SetActive(messageCards.Count==0);
        float extent=0f;
        for(int i=messageCards.Count-1;i>=0;i--)
        {
            var card=messageCards[i];
            card.root.anchoredPosition=new Vector2(0f,-extent);
            extent+=card.height+MessageGap;
        }
        float height=Mathf.Max(viewport.height,extent);
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
        messageScroll.StopMovement();
        float scrollRange=height-viewport.height;
        float offset=scrollToTop || oldOffset<1f?0f:oldOffset+height-oldHeight;
        messageScroll.verticalNormalizedPosition=scrollRange>0f?1f-Mathf.Clamp01(offset/scrollRange):1f;
    }

    void ReportLunarImpact(LunarDelivery.CrashReport report)
    {
        SaveCrewMemorials();
        ReportImportantEvent(NoticeKind.Emergency,
            "Связь с ракетой потеряна\n\n"+report.Losses);
    }
}
