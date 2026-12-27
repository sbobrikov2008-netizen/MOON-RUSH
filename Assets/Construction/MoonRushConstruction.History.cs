using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    enum JournalCategory { General, Guidance }

    sealed class JournalMessage
    {
        internal NoticeKind kind;
        internal JournalCategory category;
        internal string sender,message,title;
        internal long utcTicks, arrivalUtcTicks;
        internal bool unread;
    }

    const string MissionControl="Центр управления полётами";
    readonly List<JournalMessage> messageArchive=new List<JournalMessage>();
    int unreadMessages;
    int journalPage;
    RectTransform messagePage;
    JournalWindowDrag journalDrag;
    readonly Image[] journalTabs=new Image[4];
    readonly TextMeshProUGUI[] journalTabLabels=new TextMeshProUGUI[4];
    bool confirmClearMessages;
    RectTransform messageHistory;
    ScrollRect messageScroll;
    const float HistoryWidth=574f, MessageGap=8f;
    readonly List<(RectTransform root,float height,JournalMessage entry)> messageCards=new List<(RectTransform,float,JournalMessage)>();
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
        var header=Stretch("Перемещение журнала",messageHistory,0f,489f,55f,0f);
        Fill(header,Color.clear);
        journalDrag=header.gameObject.AddComponent<JournalWindowDrag>();
        journalDrag.Initialize(messageHistory,(RectTransform)canvas);
        Label(Rect("Messages heading",header,TopLeft,TopLeft,new Vector2(14f,-12f),new Vector2(290f,34f)),
            "Журнал связи",20,Light,FontStyles.Bold);
        var close=Rect("Close messages",messageHistory,Vector2.one,Vector2.one,new Vector2(-11f,-10f),new Vector2(36f,32f));
        HudButton(close,()=>ShowMessageHistory(false));
        Centered(close,"×",22,Light);
        float tabWidth=(HistoryWidth-52f)/4f;
        string[] labels={"Все сообщения","Важные","Финансы","Госпрограмма"};
        for(int i=0;i<journalTabs.Length;i++)
        {
            int tab=i;
            var rect=Rect("Journal tab",messageHistory,TopLeft,TopLeft,
                new Vector2(14f+i*(tabWidth+8f),-51f),new Vector2(tabWidth,34f));
            HudButton(rect,()=>OpenJournalPage(tab));
            journalTabs[i]=rect.GetComponent<Image>();
            journalTabLabels[i]=Centered(rect,labels[i],14,Light);
        }
        messagePage=Stretch("Сообщения",messageHistory,0f,0f,0f,0f);
        var viewport=Stretch("Message history viewport",messagePage,14f,58f,25f,95f);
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
        var track=Stretch("Message scrollbar",messagePage,HistoryWidth-21f,58f,13f,95f);
        Round(Fill(track,HudTile));
        var thumb=Stretch("Message scroll handle",track,0f,0f,0f,0f);
        var scrollbar=track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction=Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect=thumb;
        var handle=Fill(thumb,Accent);
        Round(handle);
        scrollbar.targetGraphic=handle;
        messageScroll.verticalScrollbar=scrollbar;

        var clear=Rect("Clear messages",messagePage,new Vector2(1f,0f),new Vector2(1f,0f),new Vector2(-14f,12f),new Vector2(213f,35f));
        HudButton(clear,ClearMessageHistory);
        clearMessagesLabel=Centered(clear,"Очистить историю",14,Light);
        CreateFinance();
        CreateGovernment();
        PositionMessageHistory();
        messageHistory.gameObject.SetActive(false);
    }

    static (string sender,string body) NoticeContent(string message)
    {
        string sender=MissionControl;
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

    static readonly System.Globalization.CultureInfo JournalCulture=
        System.Globalization.CultureInfo.GetCultureInfo("ru-RU");

    static string FormatLocalTimestamp(long utcTicks)
    {
        if(utcTicks<=0 || utcTicks>System.DateTime.MaxValue.Ticks) return string.Empty;
        var local=new System.DateTime(utcTicks,System.DateTimeKind.Utc).ToLocalTime();
        return local.ToString("d MMMM yyyy '·' HH:mm",JournalCulture);
    }

    bool VisibleInJournal(JournalMessage entry) => journalPage!=1 || entry.category==JournalCategory.Guidance;

    void ArchiveNotice(NoticeKind kind,string message) => ArchiveNotice(kind,message,0);

    void ArchiveNotice(NoticeKind kind,string message,long arrivalUtcTicks=0,string title=null,
        JournalCategory category=JournalCategory.General)
    {
        var (sender,body)=NoticeContent(message);
        var entry=new JournalMessage{kind=kind,sender=sender,message=body,title=title,utcTicks=System.DateTime.UtcNow.Ticks,arrivalUtcTicks=arrivalUtcTicks,category=category};
        bool visible=messageHistory!=null && messageHistory.gameObject.activeSelf &&
            journalPage<2 && VisibleInJournal(entry);
        entry.unread=!visible;
        messageArchive.Add(entry);
        if(visible) RenderMessageHistory();
        SyncMessageBadge();
    }

    static bool IsLegacyGuidance(string sender,string body)
    {
        if(sender!=MissionControl || string.IsNullOrEmpty(body)) return false;
        return body.StartsWith("Для основания лунной базы рекомендуем построить следующие сооружения:") ||
            body=="Для полноценной работы базы необходимо построить командный пункт" ||
            body=="Постройте командный пункт, чтобы начать работу базы." ||
            body.StartsWith("Установите шлюз, чтобы экипаж мог безопасно попасть") ||
            body.StartsWith("Соедините шлюз с сооружениями, чтобы экипаж мог перемещаться") ||
            body.StartsWith("Рекомендуем построить жилой модуль для проживания") ||
            body.StartsWith("Рекомендуем подключить солнечную электростанцию") ||
            body.StartsWith("Рекомендуем построить ангар и доставить луноход.");
    }

    void OpenJournalPage(int page)
    {
        if(page==2) ShowFinance();
        else if(page==3) ShowGovernment();
        else SelectJournalTab(page==1);
    }

    void SelectJournalTab(bool important)
    {
        SelectJournalPage(important?1:0);
        foreach(var entry in messageArchive)
            if(VisibleInJournal(entry)) entry.unread=false;
        SyncMessageBadge();
        ClearJournalCards();
        RenderMessageHistory(true);
    }

    void SelectJournalPage(int page)
    {
        journalPage=page;
        messagePage.gameObject.SetActive(page<2);
        financePage.gameObject.SetActive(page==2);
        governmentPage.gameObject.SetActive(page==3);
        for(int i=0;i<journalTabs.Length;i++)
        {
            journalTabs[i].color=i==page?UiMint:HudTile;
            journalTabLabels[i].color=i==page?Panel:Light;
        }
    }

    bool JournalBlocksTravelInput() =>
        messageHistory!=null && messageHistory.gameObject.activeInHierarchy &&
        (journalDrag.IsDragging || RectTransformUtility.RectangleContainsScreenPoint(messageHistory,Input.mousePosition));

    void SyncMessageBadge()
    {
        unreadMessages=0;
        foreach(var entry in messageArchive) if(entry.unread) unreadMessages++;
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
        OpenJournalPage(journalPage);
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
        ShowMessageHistory(true);
    }

    void ClearJournalCards()
    {
        foreach(var card in messageCards)
        {
            card.root.gameObject.SetActive(false);
            Destroy(card.root.gameObject);
        }
        messageCards.Clear();
    }

    void DeleteMessage(RectTransform card)
    {
        int index=messageCards.FindIndex(item=>item.root==card);
        if(index<0) return;
        messageArchive.Remove(messageCards[index].entry);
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
        int rendered=0;
        foreach(var entry in messageArchive)
        {
            if(!VisibleInJournal(entry) || rendered++<messageCards.Count) continue;
            Color color=entry.kind switch
            {
                NoticeKind.Emergency=>NoticeRed,
                NoticeKind.Warning=>NoticeYellow,
                NoticeKind.Positive=>new Color32(139,227,177,255),
                _=>new Color32(170,194,215,255)
            };
            var card=Rect("Message card",content,TopLeft,TopLeft,Vector2.zero,Vector2.zero);
            card.anchorMax=Vector2.one;
            Round(Fill(card,Color.Lerp(HudTile,color,.64f)));
            var surface=Fill(Stretch("Message surface",card,1.5f,1.5f,1.5f,1.5f),HudTile);
            Round(surface);
            surface.raycastTarget=false;
            string serviceIcon=entry.sender switch
            {
                "Служба снабжения"=>"PortCargo",
                "Главный инженер"=>"HudWorker",
                "Научный отдел" or "Научная группа"=>"HudResearch",
                _=>"PortFlightLog"
            };
            JournalIcon(card,serviceIcon,10f,9f,22f,color);
            MessageLabel("Sender",entry.sender,39f,7f,15,color,FontStyles.Bold);
            MessageLabel("Time",FormatLocalTimestamp(entry.utcTicks),39f,26f,12,new Color32(178,199,217,255),FontStyles.Normal);
            float offset=47f;
            if(!string.IsNullOrEmpty(entry.title))
                offset+=AddLine(entry.title,12f,15,FontStyles.Bold);
            string arrival=FormatLocalTimestamp(entry.arrivalUtcTicks);
            if(!string.IsNullOrEmpty(arrival))
                offset+=AddLine("Прибытие: "+arrival,12f,15,FontStyles.Normal);
            foreach(string line in (entry.message??string.Empty).Split('\n'))
            {
                if(entry.title=="Доставка на Луну" && entry.arrivalUtcTicks==0 &&
                    line.StartsWith("Прибытие: Сутки ",System.StringComparison.Ordinal)) continue;
                if(line.Length==0) { offset+=5f; continue; }
                string resourceIcon=line.StartsWith("• Продовольствие —")?"HudFood":
                    line.StartsWith("• Вода —")?"HudWater":line.StartsWith("• Кислород —")?"HudOxygen":null;
                if(resourceIcon==null) offset+=AddLine(line,12f,15,FontStyles.Normal);
                else
                {
                    JournalIcon(card,resourceIcon,12f,offset+1f,16f,color);
                    offset+=AddLine(line.Substring(2),34f,15,FontStyles.Normal);
                }
            }
            float cardHeight=offset+9f;

            TextMeshProUGUI MessageLabel(string name,string value,float left,float top,int size,Color tint,FontStyles style)
            {
                var rect=Rect(name,card,TopLeft,TopLeft,new Vector2(left,-top),
                    new Vector2(Mathf.Max(1f,viewport.width-left-(top<46f?44f:12f)),20f));
                var label=Label(rect,value,size,tint,style);
                label.alignment=TextAlignmentOptions.TopLeft;
                WrapText(label);
                label.overflowMode=TextOverflowModes.Overflow;
                return label;
            }

            float AddLine(string value,float left,int size,FontStyles style)
            {
                var label=MessageLabel("Message",value,left,offset,size,Color.white,style);
                float width=Mathf.Max(1f,viewport.width-left-12f-label.margin.x-label.margin.z);
                return Mathf.Ceil(MeasureLabel(label,value,width).y)+3f;
            }
            card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,cardHeight);
            var delete=Rect("Delete message",card,Vector2.one,Vector2.one,new Vector2(-7f,-4f),new Vector2(30f,26f));
            HudButton(delete,()=>DeleteMessage(card));
            var bin=Fill(Rect("Bin",delete,Middle,Middle,new Vector2(0f,-2f),new Vector2(10f,9f)),Light);
            var lid=Fill(Rect("Lid",delete,Middle,Middle,new Vector2(0f,4f),new Vector2(13f,2f)),Light);
            var grip=Fill(Rect("Handle",delete,Middle,Middle,new Vector2(0f,6f),new Vector2(5f,2f)),Light);
            bin.raycastTarget=lid.raycastTarget=grip.raycastTarget=false;
            messageCards.Add((card,cardHeight,entry));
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
        float scrollOffset=scrollToTop || oldOffset<1f?0f:oldOffset+height-oldHeight;
        messageScroll.verticalNormalizedPosition=scrollRange>0f?1f-Mathf.Clamp01(scrollOffset/scrollRange):1f;
    }

    void JournalIcon(RectTransform card,string resource,float x,float y,float size,Color tint)
    {
        var rect=Rect("Journal icon",card,TopLeft,TopLeft,new Vector2(x,-y),new Vector2(size,size));
        var icon=Picture(rect,Resources.Load<Texture2D>("Dashboard/"+resource));
        icon.color=tint;
        icon.raycastTarget=false;
    }

    void ReportLunarImpact(LunarDelivery.CrashReport report)
    {
        SaveCrewMemorials();
        ReportImportantEvent(NoticeKind.Emergency,
            "Связь с ракетой потеряна\n\n"+report.Losses);
    }
}
