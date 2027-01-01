using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    LunarEconomy.Save economy=new();
    readonly List<LunarEconomy.Entry> cashEntries=new();
    readonly List<LunarEconomy.ReturnFlight> commercialFlights=new();
    TextMeshProUGUI budgetAmount,financeSummary,financeFilterLabel;
    RectTransform financePage,financeContent;
    ScrollRect financeScroll;
    int financeFilter=-1;
    const int FinancePageSize=20;
    int financeOffset;
    readonly List<GameObject> financeRows=new();
    LunarEconomy.Entry expandedFinanceEntry;
    sealed class CableQuote
    {
        internal BuildingInstance source,target,first,second;
        internal Vector3[] route;
        internal bool peer;
    }
    readonly List<CableQuote> cableQuotes=new();
    RectTransform cableQuotePanel;
    TextMeshProUGUI cableQuoteText;
    SolarPowerCable cableToRemove;
    BuildingInstance cableKeyA,cableKeyB;
    readonly List<RawImage> returnMarkers=new();
    readonly List<TransferRoute> returnRoutes=new();

    static string Cash(long amount)=>LunarEconomy.Dollars(amount);

    bool CanPay(long cost)
    {
        if(cost>=0 && flightBudget>=cost) return true;
        Notify(NoticeKind.Warning,$"Недостаточно средств. Требуется {Cash(cost)}, доступно {Cash(flightBudget)}.");
        return false;
    }

    void RecordMoney(string title,LunarEconomy.Category category,long amount,string detail=null,long savings=0)
    {
        if(amount==0 && savings==0) return;
        flightBudget+=amount;
        cashEntries.Add(new LunarEconomy.Entry{title=title,category=category,amount=amount,
            balance=flightBudget,detail=detail,savings=savings,utcTicks=DateTime.UtcNow.Ticks});
        if(budgetAmount!=null) budgetAmount.text=Cash(flightBudget);
        RefreshButtons();
        RefreshFinance();
    }

    static long RouteCost(IReadOnlyList<Vector3> route,long rate)
    {
        double meters=0;
        for(int i=1;i<route.Count;i++) meters+=Vector3.Distance(route[i-1],route[i]);
        return (long)Math.Ceiling(meters*rate);
    }

    static long EarthItemCost(LunarDelivery.Cargo item) => item.Robot?LunarEconomy.RoverPrice:
        item.Supply>=0?LunarEconomy.CargoPrices[item.Supply]:item.Module.HasValue?LunarEconomy.Structure(item.Module.Value):0;

    long EarthCargoCost()
    {
        long cost=0;
        foreach(var item in delivery.Items) cost+=EarthItemCost(item)*item.Count;
        return cost;
    }

    void Grant(int index,bool earned)
    {
        if(!earned || (economy.grants & (1L<<index))!=0) return;
        economy.grants|=1L<<index;
        var grant=LunarEconomy.Grants[index];
        RecordMoney(grant.title,LunarEconomy.Category.Grant,grant.amount);
        ArchiveNotice(NoticeKind.Positive,$"Центр управления полётами\nПравительство США выделило {Cash(grant.amount)}. Основание — {grant.title.ToLowerInvariant()}.");
    }

    static readonly string[] GovernmentConditions=
    {
        "Высадить на Луне хотя бы одного члена экипажа.",
        "Построить, подключить и запустить командный пункт.",
        "Полностью покрыть потребность жителей выработкой кислорода.",
        "Полностью покрыть потребность жителей добычей воды.",
        "Полностью покрыть потребность жителей производством еды.",
        "Покрывать все три потребности непрерывно 10 игровых суток.",
        "Ввести в работу научную лабораторию.",
        "Довести число живых жителей Луны до 10.",
        "Запустить добычу лунита и фактическую переработку сырья.",
        "Произвести первую партию ракетного топлива.",
        "Довести число живых жителей Луны до 50.",
        "Довести число живых жителей Луны до 100."
    };
    int runningIndustryStages;
    RectTransform governmentPage;
    TextMeshProUGUI governmentSummary;
    readonly TextMeshProUGUI[] governmentStatuses=new TextMeshProUGUI[GovernmentConditions.Length];

    bool ReceivedGrant(int index)=>(economy.grants & (1L<<index))!=0;

    void TickGrants(double elapsedDays)
    {
        bool lab=false, mine=false, refinery=false, fuel=false;
        foreach(var building in placed)
        {
            if(building==null || building.EffectiveWork<=0f) continue;
            switch(building.Kind)
            {
                case BuildingKind.ScienceLab: case BuildingKind.ResearchModule: lab=true; break;
                case BuildingKind.MaterialsStation: mine|=building.IsProducing; break;
                case BuildingKind.Refinery: refinery|=industry.FactoryRate(building)>0d; break;
                case BuildingKind.FuelWorks: fuel|=industry.FactoryRate(building)>0d; break;
            }
        }
        bool Support(int resource)=>staffingTotal>0 && dailyOutput[resource]>=dailyDemand[resource];
        bool oxygen=Support(2), water=Support(1), food=Support(0);
        economy.supportedDays=oxygen && water && food?economy.supportedDays+elapsedDays:0d;
        Grant(1,CommandPost()?.EffectiveWork>0f);
        Grant(2,oxygen); Grant(3,water); Grant(4,food);
        Grant(5,economy.supportedDays>=LunarEconomy.FullSupportDays);
        runningIndustryStages=(mine?1:0)+(refinery?1:0);
        Grant(6,lab); Grant(7,staffingTotal>=10); Grant(8,mine && refinery);
        Grant(9,fuel); Grant(10,staffingTotal>=50); Grant(11,staffingTotal>=100);
        RefreshGovernment();
    }

    void CreateGovernment()
    {
        governmentPage=Stretch("Госпрограмма",messageHistory,14f,12f,14f,95f);
        Round(Fill(governmentPage,HudSurface));
        governmentSummary=StatLabel(governmentPage,"",8,5,522,53,16,StatsMint,FontStyles.Bold);
        var list=TravelScroll(governmentPage,6,6,6,62,out _);
        const float rowHeight=94f;
        for(int i=0;i<governmentStatuses.Length;i++)
        {
            var grant=LunarEconomy.Grants[i];
            var row=Rect("Цель госпрограммы",list,TopLeft,TopLeft,new Vector2(0,-i*(rowHeight+6)),new Vector2(528,rowHeight));
            Round(Fill(row,HudTile));
            var title=StatLabel(row,grant.title,10,5,344,23,15,Light,FontStyles.Bold);
            FitHudText(title,12,15);
            var amount=StatLabel(row,Cash(grant.amount),358,5,159,23,15,StatsMint);
            amount.alignment=TextAlignmentOptions.MidlineRight;
            var condition=StatLabel(row,GovernmentConditions[i],10,31,506,30,13,Light);
            WrapText(condition);
            governmentStatuses[i]=StatLabel(row,"",10,62,506,26,13,Light);
        }
        list.sizeDelta=new Vector2(0,governmentStatuses.Length*(rowHeight+6));
        governmentPage.gameObject.SetActive(false);
    }

    void ShowGovernment()
    {
        SelectJournalPage(3);
        RefreshGovernment();
    }

    void RefreshGovernment()
    {
        if(governmentPage==null || !governmentPage.gameObject.activeInHierarchy) return;
        long funding=0L;
        int completed=0;
        for(int i=0;i<governmentStatuses.Length;i++)
        {
            bool received=ReceivedGrant(i);
            if(received)
            {
                completed++;
                funding+=LunarEconomy.Grants[i].amount;
            }
            var status=governmentStatuses[i];
            string text=received?"✓  Грант получен":GovernmentProgress(i);
            if(status.text!=text) status.text=text;
            status.color=received?StatsMint:Muted;
        }
        string summary=$"Получено {Cash(funding)}\nВыполнено целей {completed} / {governmentStatuses.Length}";
        if(governmentSummary.text!=summary) governmentSummary.text=summary;
    }

    string GovernmentProgress(int index)
    {
        string Support(int resource)
        {
            if(dailyDemand[resource]<=0d) return "Ожидается прибытие экипажа";
            double coverage=System.Math.Min(100d,100d*dailyOutput[resource]/dailyDemand[resource]);
            return $"Покрытие потребности {System.Math.Floor(coverage):0}% / 100%";
        }
        return index switch
        {
            2=>Support(2),3=>Support(1),4=>Support(0),
            5=>$"Поддержано непрерывно {System.Math.Min(LunarEconomy.FullSupportDays,economy.supportedDays):0.0} / {LunarEconomy.FullSupportDays} сут.",
            0=>"Высадок с экипажем 0 / 1",
            7=>$"Жителей {staffingTotal} / 10",8=>$"Работающих этапов {runningIndustryStages} / 2",
            10=>$"Жителей {staffingTotal} / 50",11=>$"Жителей {staffingTotal} / 100",
            _=>"Грант ожидает выполнения условия"
        };
    }

    void RecommendGovernmentMilestones()
    {
        if(!ReceivedGrant(0)) return;
        if(!ReceivedGrant(1))
        {
            Advise("finance-command",$"Подключите командный пункт к энергосети и обеспечьте его работником. За запуск действующего пункта предусмотрено {Cash(LunarEconomy.Grants[1].amount)}.");
            return;
        }
        if(!ReceivedGrant(5))
            Advise("finance-support","Обеспечьте потребности базы собственной выработкой. "+
                $"Гранты за кислород, воду и еду составляют {Cash(LunarEconomy.Grants[2].amount)}, {Cash(LunarEconomy.Grants[3].amount)} и {Cash(LunarEconomy.Grants[4].amount)} соответственно. "+
                $"Поддерживайте самообеспечение {LunarEconomy.FullSupportDays} суток, чтобы получить ещё {Cash(LunarEconomy.Grants[5].amount)}.");
        if(ReceivedGrant(5) && !ReceivedGrant(7))
            Advise("finance-crew",$"Когда жизнеобеспечение стабильно, расширьте жилые модули и доведите население базы до 10 человек. Грант составит {Cash(LunarEconomy.Grants[7].amount)}.");
        if(ReceivedGrant(2) && ReceivedGrant(3) && ReceivedGrant(4) && !ReceivedGrant(9))
            Advise("finance-industry",$"Следующий этап — рабочая лаборатория ({Cash(LunarEconomy.Grants[6].amount)}), добыча и переработка лунита ({Cash(LunarEconomy.Grants[8].amount)}), затем первая партия топлива ({Cash(LunarEconomy.Grants[9].amount)}).");
    }

    void CreateBudget(Transform canvas)
    {
        var anchor=new Vector2(.5f,1f);
        var button=Rect("Общий бюджет",canvas,anchor,anchor,new Vector2(0,-17f),new Vector2(256f,50f));
        HudButton(button,()=>
        {
            messageHistory.gameObject.SetActive(true);
            ShowFinance();
        });
        var wallet=Rect("Кошелёк",button,TopLeft,TopLeft,new Vector2(12f,-12f),new Vector2(26f,26f));
        TravelLine(wallet,new Vector2(2,7),new Vector2(23,7),1.5f,UiMint);
        TravelLine(wallet,new Vector2(2,7),new Vector2(2,20),1.5f,UiMint);
        TravelLine(wallet,new Vector2(2,20),new Vector2(23,20),1.5f,UiMint);
        TravelLine(wallet,new Vector2(23,20),new Vector2(23,7),1.5f,UiMint);
        TravelLine(wallet,new Vector2(2,20),new Vector2(20,24),1.5f,UiMint);
        TravelLine(wallet,new Vector2(16,13),new Vector2(25,13),2f,UiMint);
        StatLabel(button,"Бюджет программы",49,4,197,17,12,Light);
        budgetAmount=StatLabel(button,Cash(flightBudget),49,21,197,25,18,StatsMint,FontStyles.Bold);
        cableQuotePanel=Rect("Электрический кабель",canvas,Vector2.zero,Vector2.zero,
            new Vector2(26f,86f),new Vector2(405f,110f));
        Round(Fill(cableQuotePanel,HudSurface));
        cableQuoteText=StatLabel(cableQuotePanel,"",12,4,375,57,14,Light);
        var accept=Rect("Подтвердить кабель",cableQuotePanel,Vector2.zero,Vector2.zero,
            new Vector2(12f,12f),new Vector2(222f,33f));
        HudButton(accept,ConfirmCableQuote);
        Centered(accept,"Подтвердить",14,StatsMint);
        var next=Rect("Отложить кабель",cableQuotePanel,Vector2.zero,Vector2.zero,
            new Vector2(244f,12f),new Vector2(150f,33f));
        HudButton(next,()=>
        {
            if(cableToRemove!=null) cableToRemove=null;
            else if(cableQuotes.Count>0) cableQuotes.RemoveAt(0);
            RefreshCableQuote();
        });
        Centered(next,"Отмена",14,Light);
        cableQuotePanel.gameObject.SetActive(false);
    }

    void CreateFinance()
    {
        financePage=Stretch("Финансы",messageHistory,14f,12f,14f,95f);
        Round(Fill(financePage,HudSurface));
        financeSummary=StatLabel(financePage,"",8,5,520,82,14,Light);
        var filter=Rect("Категория",financePage,TopLeft,TopLeft,new Vector2(8f,-90f),new Vector2(235f,30f));
        HudButton(filter,()=>
        {
            financeFilter=financeFilter==5?-1:financeFilter+1;
            financeOffset=0;
            RefreshFinance();
        });
        financeFilterLabel=Centered(filter,"",13,Light);
        TravelButton(financePage,"‹",252,0,45,30,()=>{financeOffset=Math.Max(0,financeOffset-FinancePageSize); RefreshFinance();})
            .GetComponent<RectTransform>().anchoredPosition=new Vector2(252,-90);
        TravelButton(financePage,"›",306,0,45,30,()=>
        {
            if(financeOffset+FinancePageSize<FinanceCount()) financeOffset+=FinancePageSize;
            RefreshFinance();
        }).GetComponent<RectTransform>().anchoredPosition=new Vector2(306,-90);
        financeContent=TravelScroll(financePage,6,6,6,126,out financeScroll);
        financePage.gameObject.SetActive(false);
    }

    int FinanceCount()
    {
        int count=0;
        foreach(var entry in cashEntries) if(financeFilter<0 || (int)entry.category==financeFilter) count++;
        return count;
    }

    static string CategoryName(int category)=>category switch
    {
        0=>"Строительство",1=>"Рейсы",2=>"Топливо",3=>"Гранты",4=>"Продажа",5=>"Возврат",_=>"Все операции"
    };

    void ShowFinance()
    {
        SelectJournalPage(2);
        RefreshFinance();
    }

    void RefreshFinance(bool resetScroll=true)
    {
        if(financePage==null || !financePage.gameObject.activeSelf || !messageHistory.gameObject.activeSelf) return;
        long credits=0,debits=0,commerce=0,grants=0,savings=0;
        foreach(var entry in cashEntries)
        {
            if(entry.amount>=0) credits+=entry.amount;
            else debits-=entry.amount;
            if(entry.category==LunarEconomy.Category.Commerce) commerce+=entry.amount;
            if(entry.category==LunarEconomy.Category.Grant) grants+=entry.amount;
            savings+=entry.savings;
        }
        financeSummary.text=$"Баланс {Cash(flightBudget)}\nПоступления {Cash(credits)}  ·  Расходы {Cash(debits)}\n"+
            $"Продажи {Cash(commerce)}  ·  Гранты {Cash(grants)}\nЭкономия на топливе {Cash(savings)}";
        financeFilterLabel.text=CategoryName(financeFilter);
        foreach(var row in financeRows) {row.SetActive(false); Destroy(row);}
        financeRows.Clear();
        int skip=financeOffset;
        float offset=0f;
        for(int i=cashEntries.Count-1;i>=0 && financeRows.Count<FinancePageSize;i--)
        {
            var entry=cashEntries[i];
            if(financeFilter>=0 && (int)entry.category!=financeFilter) continue;
            if(skip-- >0) continue;
            bool expanded=entry==expandedFinanceEntry && !string.IsNullOrEmpty(entry.detail);
            float rowHeight=expanded?200f:110f;
            var row=Rect("Операция",financeContent,TopLeft,TopLeft,new Vector2(0,-offset),new Vector2(515,rowHeight));
            Round(Fill(row,HudTile));
            StatIcon(row,entry.category switch
            {
                LunarEconomy.Category.Construction=>"HudWorker",LunarEconomy.Category.Fuel=>"HudFuel",
                LunarEconomy.Category.Grant=>"HudPeople",LunarEconomy.Category.Commerce=>"PortCargo",
                LunarEconomy.Category.Salvage=>"PortCancel",_=>"PortAscent"
            },8,8,21);
            var title=StatLabel(row,$"{entry.title} · {Cash(entry.amount)}",35,6,468,22,14,
                entry.amount>=0?StatsMint:StatsRed,FontStyles.Bold);
            FitHudText(title,11,14);
            StatLabel(row,$"{CategoryName((int)entry.category)}  ·  {FormatLocalTimestamp(entry.utcTicks)}",35,31,468,20,12,Light);
            StatLabel(row,$"Баланс {Cash(entry.balance)}",35,54,468,22,13,Light);
            if(!string.IsNullOrEmpty(entry.detail))
            {
                var details=Rect("Расчёт операции",row,TopLeft,TopLeft,new Vector2(33,-78),new Vector2(470,25));
                HudButton(details,()=>
                {
                    expandedFinanceEntry=expanded?null:entry;
                    RefreshFinance(false);
                });
                Centered(details,expanded?"Скрыть расчёт":"Показать расчёт",12,Light);
                if(expanded)
                {
                    var calculation=StatLabel(row,entry.detail,35,111,465,82,12,Light);
                    WrapText(calculation);
                    FitHudText(calculation,10,12);
                }
            }
            financeRows.Add(row.gameObject);
            offset+=rowHeight+6f;
        }
        financeContent.sizeDelta=new Vector2(0f,offset);
        if(resetScroll) financeScroll.verticalNormalizedPosition=1f;
    }

    void QuoteCable(BuildingInstance source,BuildingInstance target,Vector3[] route,
        BuildingInstance first=null,BuildingInstance second=null)
    {
        bool peer=first!=null && second!=null;
        first=peer?first:source;
        second=peer?second:target;
        foreach(var quote in cableQuotes)
            if(quote.first==first && quote.second==second) return;
        cableQuotes.Add(new CableQuote{source=source,target=target,route=route,first=first,second=second,peer=peer});
        RefreshCableQuote();
    }

    void RefreshCableQuote()
    {
        if(cableQuotePanel==null) return;
        cableQuotes.RemoveAll(quote=>quote.source==null || quote.target==null ||
            !quote.source.isActiveAndEnabled || !quote.target.isActiveAndEnabled ||
            (quote.peer?solarPeers.ContainsKey((quote.first,quote.second)):powerCables.ContainsKey(quote.source)));
        bool show=travelScreen==0 && (cableToRemove!=null || cableQuotes.Count>0);
        if(cableQuotePanel.gameObject.activeSelf!=show) cableQuotePanel.gameObject.SetActive(show);
        if(!show) return;
        if(cableToRemove!=null)
        {
            cableQuoteText.text=$"Снять электрический кабель · оплачено {Cash(cableToRemove.PaidCost)}"+
                $"\nВозврат {Cash(LunarEconomy.Refund(cableToRemove.PaidCost))}";
            return;
        }
        var pending=cableQuotes[0];
        cableQuoteText.text=$"Кабель · {pending.source.Definition.title} → {pending.target.Definition.title}"+
            $"\nСтоимость {Cash(RouteCost(pending.route,LunarEconomy.ConstructionRate(LunarEconomy.CablePerMeter)))} · предложений {cableQuotes.Count}";
    }

    void RequestCableRemoval(BuildingInstance site)
    {
        foreach(var cable in powerCables)
            if(cable.Key==site && cable.Value!=null)
            {
                cableKeyA=cable.Key;
                cableKeyB=null;
                cableToRemove=cable.Value;
                RefreshCableQuote();
                return;
            }
        foreach(var cable in solarPeers)
            if(cable.Value!=null && (cable.Key.a==site || cable.Key.b==site))
            {
                (cableKeyA,cableKeyB)=cable.Key;
                cableToRemove=cable.Value;
                RefreshCableQuote();
                return;
            }
        Notify(NoticeKind.Information,"У сооружения нет подключённого кабеля.");
    }

    void ConfirmCableQuote()
    {
        if(cableToRemove!=null)
        {
            long refund=LunarEconomy.Refund(cableToRemove.PaidCost);
            if(cableKeyB==null) powerCables.Remove(cableKeyA);
            else solarPeers.Remove((cableKeyA,cableKeyB));
            cableToRemove.gameObject.SetActive(false);
            Destroy(cableToRemove.gameObject);
            cableToRemove=null;
            RefreshPower();
            RecordMoney("Демонтаж кабеля",LunarEconomy.Category.Salvage,refund);
            RefreshCableQuote();
            return;
        }
        RefreshCableQuote();
        if(cableQuotes.Count==0 || travelScreen!=0) return;
        var pending=cableQuotes[0];
        long price=RouteCost(pending.route,LunarEconomy.ConstructionRate(LunarEconomy.CablePerMeter));
        if(!CanPay(price)) return;
        var installed=SolarPowerCable.Install(pending.source,pending.target,pending.route);
        installed.PaidCost=price;
        if(pending.peer) solarPeers.Add((pending.first,pending.second),installed);
        else powerCables.Add(pending.source,installed);
        cableQuotes.RemoveAt(0);
        RecordMoney("Электрический кабель",LunarEconomy.Category.Construction,-price);
        RefreshCableCrossings();
        RefreshCableQuote();
    }

    void SaveEconomy()
    {
        economy.balance=flightBudget;
        economy.entries=cashEntries.ToArray();
        economy.flights=commercialFlights.ToArray();
    }

    void RestoreEconomy(LunarEconomy.Save saved,long legacyBalance)
    {
        economy=saved??new LunarEconomy.Save{balance=Math.Max(0,legacyBalance)*LunarEconomy.LegacyDollarsPerCredit};
        flightBudget=economy.balance;
        cashEntries.Clear();
        if(economy.entries!=null) cashEntries.AddRange(economy.entries);
        commercialFlights.Clear();
        if(economy.flights!=null) commercialFlights.AddRange(economy.flights);
        if(budgetAmount!=null) budgetAmount.text=Cash(flightBudget);
    }
}
