using System.Collections.Generic;
using System.Text;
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
        messageList=Label(content,"",15,Light);
        messageList.alignment=TextAlignmentOptions.TopLeft;
        WrapText(messageList);
        messageList.overflowMode=TextOverflowModes.Overflow;
        messageScroll.content=content;
        var track=Stretch("Message scrollbar",messageHistory,361f,58f,13f,55f);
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
        messageHistory.gameObject.SetActive(false);
    }

    void ArchiveNotice(NoticeKind kind,string message)
    {
        string sender="Центр управления полётами";
        int firstBreak=message.IndexOf('\n');
        if(firstBreak>0)
        {
            string heading=message.Substring(0,firstBreak);
            if(heading is "Центр управления полётами" or "Главный инженер" or "Научная группа")
            {
                sender=heading;
                message=message.Substring(firstBreak+1);
            }
        }
        messageArchive.Add((kind,sender,message));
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
        messageArchive.Clear();
        unreadMessages=0;
        ShowMessageHistory(true);
    }

    void RenderMessageHistory(bool scrollToTop=false)
    {
        RectTransform content=messageScroll.content;
        float oldHeight=content.rect.height;
        float oldOffset=content.anchoredPosition.y;
        var text=new StringBuilder();
        for(int i=messageArchive.Count-1;i>=0;i--)
        {
            var entry=messageArchive[i];
            string color=entry.kind switch
            {
                NoticeKind.Emergency=>"#FF7D89",
                NoticeKind.Warning=>"#FFD47A",
                NoticeKind.Positive=>"#8BE3B1",
                _=>"#FFFFFF"
            };
            if(text.Length>0) text.AppendLine().AppendLine();
            text.Append("<color=").Append(color).Append("><b>").Append(entry.sender)
                .Append("</b>\n").Append(entry.message).Append("</color>");
        }
        messageList.text=text.Length==0?"Сообщений пока нет":text.ToString().TrimEnd();
        Rect viewport=messageScroll.viewport.rect;
        float width=Mathf.Max(1f,viewport.width-messageList.margin.x-messageList.margin.z);
        float height=Mathf.Max(viewport.height,Mathf.Ceil(messageList.GetPreferredValues(messageList.text,width,float.PositiveInfinity).y)+8f);
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
        messageScroll.StopMovement();
        float scrollRange=height-viewport.height;
        float offset=scrollToTop || oldOffset<1f?0f:oldOffset+height-oldHeight;
        messageScroll.verticalNormalizedPosition=scrollRange>0f?1f-Mathf.Clamp01(offset/scrollRange):1f;
    }

    void ReportLunarImpact(LunarDelivery.CrashReport report)
    {
        Notify(NoticeKind.Emergency,
            "Связь с ракетой потеряна\n\n"+report.Losses);
    }
}
