using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Craft = WorkshopOrder.Craft;
using Mark = WorkshopOrder.BookMark;

internal sealed partial class WorkshopJournalView
{
    static readonly string[] Bookmarks = { "人物", "事件", "手艺", "作品", "称号" };
    readonly HandbookInk[] tabs = new HandbookInk[Bookmarks.Length];
    readonly TMP_Text[] tabLabels = new TMP_Text[Bookmarks.Length];
    readonly GameObject[] tabsWithNews = new GameObject[Bookmarks.Length];
    readonly HandbookInk[] gauges = new HandbookInk[WorkshopOrder.CraftNames.Length];
    readonly TMP_Text[] levels = new TMP_Text[WorkshopOrder.CraftNames.Length];
    const int PerPage = 9;
    readonly HandbookInk[] seals = new HandbookInk[PerPage];
    readonly TMP_Text[] names = new TMP_Text[PerPage];
    readonly Image[] cells = new Image[PerPage];
    readonly GameObject[] newSeals = new GameObject[PerPage];
    RectTransform skills, works, honors;
    TMP_Text workName, workLine, workNote, condition, byline;
    CurtainPatternGraphic example;
    GameObject paperPrint;
    LaidPaperLight albumLight, insertedLight;
    Graphic albumTitle, insertedTitle;
    TMP_Text albumAction;
    Text insertedAction;
    Button sign;
    Text signText;
    int workIndex, selectedHonor;
    Button nextUnread;
    AudioSource sealSound;
    int pendingHonor = -1;
    float viewed;
    WorkshopOrder sealOwner;
    WorkshopOrder skillOwner;
    float skillViewed;
    const float ReadSeconds = .8f;

    static TMP_Text Letter(Transform parent, string name, Rect bounds, int size, string text = "")
    {
        var label = PaperUI.Text(parent, name, text, bounds, size);
        label.enableAutoSizing = true;
        label.fontSizeMax = size;
        label.fontSizeMin = size * .74f;
        return label;
    }

    void BuildBookmarks(RectTransform sheet)
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            var slot = (Section)i;
            var tab = HandbookInk.Add(sheet, Bookmarks[i]+"书签",
                new Rect(.196f + i*.123f,.881f,.116f,.077f), HandbookInk.Motif.Bookmark);
            tabs[i] = tab;
            tab.raycastTarget = true;
            var button = tab.gameObject.AddComponent<Button>();
            button.targetGraphic = tab;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => Browse(slot));
            tabLabels[i] = Letter(tab.transform,"页签",new Rect(.02f,.12f,.96f,.74f),28,Bookmarks[i]);
            if (slot == Section.People) continue;
            tabsWithNews[i] = HandbookInk.Add(tab.transform, "新记号", new Rect(.79f,.67f,.17f,.26f),
                HandbookInk.Motif.Dot).gameObject;
        }
        skills = PaperUI.Region(sheet, "手艺内页", new Rect(.23f,.165f,.54f,.656f));
        for (int i = 0; i < gauges.Length; i++)
        {
            float rowHeight = 1f / gauges.Length;
            var row = PaperUI.Region(skills, WorkshopOrder.CraftNames[i], new Rect(0, 1-(i+1)*rowHeight, 1, rowHeight));
            Letter(row,"工艺",new Rect(0,.2f,.245f,.6f),30,WorkshopOrder.CraftNames[i]);
            gauges[i] = HandbookInk.Add(row,"熟练度",new Rect(.281f,.382f,.48f,.236f),HandbookInk.Motif.Bamboo);
            levels[i] = Letter(row,"手艺程度",new Rect(.794f,.2f,.20f,.6f),27);
            if (i < gauges.Length-1)
                HandbookInk.Add(row,"墨线",new Rect(.014f,0,.97f,.023f),HandbookInk.Motif.Rule);
        }
        BuildWorks(sheet);
        BuildHonors(sheet);
    }

    void BuildWorks(RectTransform sheet)
    {
        works = PaperUI.Region(sheet, "作品内页", new Rect(.23f,.186f,.54f,.633f));
        workName = Letter(works, "作品名", new Rect(.03f,.848f,.94f,.117f), 36);
        var frame = PaperUI.Region(works, "帘样", new Rect(.076f,.33f,.848f,.439f));
        frame.localEulerAngles = new Vector3(0,0,-2f);
        example = frame.gameObject.AddComponent<CurtainPatternGraphic>();
        example.AlbumView = true;
        var slip = WorkshopStoryUI.Panel(works, "初纸拓样", new Rect(.15f,.34f,.70f,.42f),new Color32(255,252,232,255));
        paperPrint = slip.gameObject;
        slip.rectTransform.localEulerAngles = new Vector3(0,0,3f);
        albumLight = BindSheet(slip);
        albumTitle = Letter(slip.transform,"题字",new Rect(.10f,.35f,.80f,.34f),38,"河 湾 初 纸");
        albumAction = Letter(slip.transform, "拓样迎光", new Rect(.04f,.05f,.63f,.18f),20);
        albumAction.color = HandbookInk.Moss;
        var stamp = HandbookInk.Add(slip.transform, "村印", new Rect(.72f,.06f,.2f,.27f), HandbookInk.Motif.Seal);
        stamp.Fill(1);
        Letter(stamp.transform,"印文",new Rect(.07f,.07f,.86f,.86f),20,"河湾\n村印").color = HandbookInk.Light;
        workLine = Letter(works, "作品日期", new Rect(.015f,.17f,.97f,.098f), 26);
        workLine.color = HandbookInk.Moss;
        workNote = Letter(works, "工艺说明", new Rect(.012f,.005f,.976f,.154f), 22);
    }

    LaidPaperLight BindSheet(Image paper)
    {
        paper.raycastTarget = true;
        var view = WorkshopStoryUI.Region(paper.transform,"迎光帘纹",new Rect(0,0,1,1)).gameObject.AddComponent<LaidPaperLight>();
        var button = paper.gameObject.AddComponent<Button>();
        button.targetGraphic = paper;
        button.navigation = new Navigation {mode = Navigation.Mode.None};
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(InspectPaper);
        return view;
    }

    void InspectPaper()
    {
        if (albumLight.isActiveAndEnabled) albumLight.Toggle();
        else if (insertedLight.isActiveAndEnabled) insertedLight.Toggle();
        else return;
        RefreshPaper();
    }

    void RefreshPaper()
    {
        if (albumLight.isActiveAndEnabled)
        {
            albumTitle.enabled = !albumLight.Lit;
            albumAction.text = albumLight.Lit ? "放下  L" : "迎光看  L";
        }
        if (insertedLight.isActiveAndEnabled)
        {
            insertedTitle.enabled = !insertedLight.Lit;
            insertedAction.text = insertedLight.Lit ? "放下  L" : "迎光看  L";
        }
    }

    void BuildHonors(RectTransform sheet)
    {
        honors = PaperUI.Region(sheet, "称号内页", new Rect(.23f,.169f,.54f,.656f));
        byline = Letter(honors,"我的落款",new Rect(.03f,.911f,.94f,.088f),26);
        for (int i = 0; i < PerPage; i++)
        {
            int local = i;
            float x = i % 3 / 3f, y = .668f - (i / 3) * .219f;
            var cell = WorkshopStoryUI.Panel(honors,"印位 "+i, new Rect(x+.008f,y,.317f,.205f),Color.clear,true);
            cells[i] = cell;
            var button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = cell;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                selectedHonor = selectedHonor / PerPage * PerPage + local;
                RenderPage();
            });
            seals[i] = HandbookInk.Add(cell.transform,"印记",new Rect(.205f,.324f,.59f,.67f),HandbookInk.Motif.Honor);
            seals[i].rectTransform.localEulerAngles = new Vector3(0,0,i%2==0 ? 2f : -2f);
            names[i] = Letter(cell.transform,"称号名",new Rect(0,.009f,1,.32f),22);
            newSeals[i] = HandbookInk.Add(cell.transform, "新印", new Rect(.758f,.79f,.13f,.16f),
                HandbookInk.Motif.Dot).gameObject;
        }
        condition = Letter(honors,"来历",new Rect(.01f,.119f,.98f,.099f),22);
        sign = WorkshopStoryUI.Button(honors,"印章落款","用作落款",new Rect(.323f,.01f,.354f,.097f),
            HandbookInk.Moss,23,() =>
            {
                if (WorkshopOrder.Current?.SignWith(selectedHonor) == true) RenderPage();
            });
        signText = sign.GetComponentInChildren<Text>();
        nextUnread = WorkshopStoryUI.Button(honors,"下一枚新印","下一枚新印",new Rect(.54f,.01f,.354f,.097f),
            HandbookInk.Red,22, JumpToNextSeal);
        sealSound = honors.gameObject.AddComponent<AudioSource>();
        sealSound.playOnAwake = false;
        sealSound.ignoreListenerPause = true;
        sealSound.spatialBlend = 0;
        sealSound.clip = WorldInteractionAudio.Pickup;
        sealSound.volume = .34f;
        sealSound.pitch = .86f;
    }

    (int mark, int page) eventBookmark, personBookmark;

    void Browse(Section tab)
    {
        if (section == Section.Events) eventBookmark = (index, textPage);
        if (section == Section.People) personBookmark = (index, textPage);
        bool advanceUnread = section == Section.Events && tab == section;
        section = tab;
        var book = section == Section.People ? personBookmark : eventBookmark;
        index = book.mark;
        textPage = Mathf.Max(1, book.page);
        var order = WorkshopOrder.Current;
        if (section == Section.Events && journal.Unread.Count > 0 && (book.page == 0 || advanceUnread))
        {
            ReadNextEntry(false);
            textPage = 1;
        }
        if (section == Section.Works)
            workIndex = LatestAlbumPage(order);
        if (section == Section.Honors) selectedHonor = FirstHonor(order);
        RenderPage();
    }

    static int FirstHonor(WorkshopOrder order)
    {
        if (order == null) return 0;
        int unread = order.LatestUnreadHonor();
        if (unread >= 0) return unread;
        if (order.SignedIndex >= 0) return order.SignedIndex;
        for (int i = 0; i < WorkshopOrder.Honors.Length; i++)
            if (order.HasHonor(i)) return i;
        return 0;
    }

    void JumpToNextSeal()
    {
        int id = WorkshopOrder.Current?.LatestUnreadHonor(selectedHonor) ?? -1;
        if (id < 0) return;
        selectedHonor = id;
        RenderPage();
    }

    void ReadBookKeys(Keyboard keys)
    {
        if (keys.lKey.wasPressedThisFrame) InspectPaper();
        if (keys.tabKey.wasPressedThisFrame)
        {
            int step = keys.shiftKey.isPressed ? -1 : 1;
            Browse((Section)(((int)section + step + tabs.Length) % tabs.Length));
            return;
        }
        int offset = keys.leftArrowKey.wasPressedThisFrame ? -1 : keys.rightArrowKey.wasPressedThisFrame ? 1 : 0;
        if (section != Section.Honors)
        {
            if ((offset < 0 && previous.gameObject.activeSelf) || (offset > 0 && next.gameObject.activeSelf))
                Turn(offset);
            return;
        }
        if (keys.downArrowKey.wasPressedThisFrame) offset = 3;
        else if (keys.upArrowKey.wasPressedThisFrame) offset = -3;
        if (offset != 0)
        {
            selectedHonor = Mathf.Clamp(selectedHonor + offset, 0, WorkshopOrder.Honors.Length - 1);
            RenderPage();
        }
        else if (keys.spaceKey.wasPressedThisFrame && nextUnread.gameObject.activeSelf) JumpToNextSeal();
        else if (keys.enterKey.wasPressedThisFrame && sign.gameObject.activeSelf) sign.onClick.Invoke();
    }

    void EndHonor()
    {
        if (pendingHonor >= 0 && seals[pendingHonor % PerPage] != null)
            seals[pendingHonor % PerPage].PressAt(HandbookInk.Settled);
        pendingHonor = -1;
        sealOwner = null;
        viewed = 0;
    }

    void EndSkillGlint()
    {
        if (skillOwner == null) return;
        skillOwner = null;
        skillViewed = 0;
        for (int i = 0; i < gauges.Length; ++i)
            if (gauges[i] != null) gauges[i].Glint(0);
    }

    void AdvanceSkills(float elapsed)
    {
        if (skillOwner == null) return;
        if (skillOwner != WorkshopOrder.Current || section != Section.Skills || !skills.gameObject.activeInHierarchy)
        {
            EndSkillGlint();
            return;
        }
        skillViewed += elapsed;
        if (skillViewed >= ReadSeconds)
        {
            skillOwner.ReadPage(Mark.Skills);
            EndSkillGlint();
            RenderPage();
            return;
        }
        if (HandbookInk.ReduceMotion) return;
        for (int i = 0; i < gauges.Length; ++i)
            if ((skillOwner.NewSkills & (1 << i)) != 0)
                gauges[i].Glint(Mathf.Clamp01(skillViewed / .65f));
    }

    void AdvanceHonor(float elapsed)
    {
        if (pendingHonor < 0) return;
        if (sealOwner != WorkshopOrder.Current || section != Section.Honors ||
            selectedHonor != pendingHonor || !honors.gameObject.activeInHierarchy)
        {
            EndHonor();
            return;
        }
        float old = viewed;
        viewed += elapsed;
        if (old < HandbookInk.Settled) seals[pendingHonor % PerPage].PressAt(viewed);
        if (old < HandbookInk.Contact && viewed >= HandbookInk.Contact && sealSound.clip != null)
            sealSound.Play();
        if (viewed < ReadSeconds) return;
        sealOwner.ReadHonor(pendingHonor);
        EndHonor();
        // Do not move the selection automatically: the visible seal is the one being signed.
        RenderPage();
    }

    void TurnHandbook(int offset)
    {
        if (section == Section.Works) workIndex += offset;
        else if (section == Section.Honors)
        {
            int first = Mathf.Clamp(selectedHonor / PerPage + offset, 0, (WorkshopOrder.Honors.Length-1) / PerPage) * PerPage;
            int id = WorkshopOrder.Current?.LatestUnreadHonor(-1, first, PerPage) ?? -1;
            selectedHonor = id >= 0 ? id : first;
        }
        else return;
        RenderPage();
    }

    static Mark PageMark(Section tab) => tab switch
    {
        Section.Skills => Mark.Skills, Section.Works => Mark.Works, Section.Honors => Mark.Honors, _ => 0
    };

    bool RenderHandbook()
    {
        var order = WorkshopOrder.Current;
        bool reading = section is Section.People or Section.Events;
        if (pendingHonor >= 0 && (section != Section.Honors || pendingHonor != selectedHonor || order != sealOwner))
            EndHonor();
        if (section != Section.Skills || skillOwner != order) EndSkillGlint();
        entryPage.gameObject.SetActive(reading);
        skills.gameObject.SetActive(section == Section.Skills);
        works.gameObject.SetActive(section == Section.Works);
        honors.gameObject.SetActive(section == Section.Honors);
        if (section == Section.Works) order?.ReadPage(Mark.Works);
        else if (section == Section.Skills && order?.NewIn(Mark.Skills) == true) skillOwner = order;
        for (int i=0; i<tabs.Length; i++)
        {
            bool selected = (Section)i == section;
            tabs[i].rectTransform.anchoredPosition = new Vector2(0,selected ? 10 : 0);
            tabs[i].Fill(i, selected);
            tabLabels[i].color = selected ? HandbookInk.Light : PaperUI.Ink;
            if (tabsWithNews[i] != null)
                tabsWithNews[i].SetActive((Section)i==Section.Events ? journal.Unread.Count!=0 :
                    order?.NewIn(PageMark((Section)i)) == true);
        }
        if (reading) return false;
        ReleasePhoto();
        if (section == Section.Skills)
        {
            for (int i=0; i<gauges.Length; i++)
            {
                int progress = order?.SkillValue((Craft)i) ?? 0;
                int level = WorkshopOrder.SkillLevel(progress);
                gauges[i].Fill(progress);
                levels[i].text = WorkshopOrder.SkillNames[level];
                bool newLevel = skillOwner != null && (skillOwner.NewSkills & (1 << i)) != 0;
                levels[i].color = level == 0 ? HandbookInk.Quiet : level == 3 || newLevel ? HandbookInk.Red : HandbookInk.Moss;
            }
            Pagination(0,0);
        }
        else if (section == Section.Works) RenderWork(order);
        else RenderHonors(order);
        return true;
    }

    void Pagination(int current, int count)
    {
        previous.gameObject.SetActive(current > 0);
        next.gameObject.SetActive(current+1 < count);
        position.text = count > 1 ? $"{current+1}  /  {count}" : "";
    }

    static int AlbumCount(WorkshopOrder order) => order == null ? 0 : order.Works.Count + order.WorksOnBench +
        (order.ThreadRepaired ? 1 : 0) + (order.WarpRepaired ? 1 : 0) +
        (order.PaperLesson && order.TaughtLesson.HasValue ? 1 : 0);

    static int LatestAlbumPage(WorkshopOrder order)
    {
        int bench = order?.LatestBenchPiece() ?? -1;
        return bench >= 0 ? order.Works.Count + bench : Mathf.Max(0,AlbumCount(order)-1);
    }

    void RenderWork(WorkshopOrder order)
    {
        int count = AlbumCount(order);
        workIndex = Mathf.Clamp(workIndex,0,Mathf.Max(0,count-1));
        Pagination(workIndex,count);
        paperPrint.SetActive(false);
        example.gameObject.SetActive(count > 0);
        workName.text = workLine.text = workNote.text = "";
        if (count == 0)
        {
            workName.text = "尚无作品";
            workLine.text = "编好第一张帘，就能在这里看见它。";
            return;
        }
        example.Finish = WorkshopOrder.Surface.Dry;
        if (workIndex < order.Works.Count)
        {
            var item = order.Works[workIndex];
            workName.text = item.Style.Name;
            example.Show(item.Pattern,isSample:true,showGuide:false,finish:item.Edge);
            workLine.text = item.Day == 0 ? "工坊旧样" : "第" + "一二三四五"[item.Day-1] + "天制";
            if (item.Grade.HasValue) workLine.text += "　·　品相 " + WorkshopOrder.GradeText(item.Grade.Value);
            workNote.text = item.Edge != CurtainEdgeStyle.None ? CurtainEdgePalette.Get(item.Edge).Description :
                item.Pattern switch
                {
                    CurtainPatternKind.Turtle => "交错的丝线围成一格格龟甲纹。",
                    CurtainPatternKind.SingleThread => "单线穿行，顺着帘面留下一道细路。",
                    CurtainPatternKind.DoubleThread => "两道丝路并行，收线时松紧要一致。",
                    CurtainPatternKind.Ribbed => "经纬交错，细密的纹路一道挨着一道。",
                    CurtainPatternKind.TiedFlower => "两行交错，扎紧花心。",
                    _ => "细竹丝并排铺开，用线一道道缚紧。"
                };
            return;
        }
        int rest = workIndex - order.Works.Count;
        int onBench = order.WorksOnBench;
        if (rest < onBench)
        {
            var piece = order.BenchWork(rest);
            workName.text = piece.title;
            example.Finish = piece.finish;
            example.Show(CurtainPatternKind.None,isSample:true,showGuide:false);
            workLine.text = (piece.finish == WorkshopOrder.Surface.Woven ? "编帘 " : "综合品相 ") +
                WorkshopOrder.GradeText(piece.grade);
            workNote.text = piece.note;
            return;
        }
        rest -= onBench;
        int repairs = (order.ThreadRepaired ? 1 : 0) + (order.WarpRepaired ? 1 : 0);
        if (rest < repairs)
        {
            bool first = rest == 0 && order.ThreadRepaired;
            workName.text = first ? "旧帘 · 补线" : "旧帘 · 压边";
            workLine.text = "第四天修";
            workNote.text = first ? "沿原来的纹路，把断掉的一道线接回去。" : "把翘起的松边拉平，再交给老周。";
            example.Show(first ? CurtainPatternKind.Turtle : CurtainPatternKind.None,isSample:true,showGuide:false);
            return;
        }
        example.gameObject.SetActive(false);
        paperPrint.SetActive(true);
        workName.text = "艾琳的第一张纸";
        var sample = WorkshopOrder.SampleAt(order.SelectedSample);
        albumLight.Prepare(sample.Pattern,order.HasPawPrint);
        RefreshPaper();
        workLine.text = $"艾琳手捞　·　{sample.Name}";
        workNote.text = order.PaperDestinationText;
    }

    void RenderHonors(WorkshopOrder order)
    {
        var list = WorkshopOrder.Honors;
        int start = selectedHonor / PerPage * PerPage;
        Pagination(start / PerPage, (list.Length + PerPage-1) / PerPage);
        byline.text = order == null || order.SignedIndex < 0 ? "称 号 印 谱" : "落款　" + order.Signature;
        for (int i=0; i<PerPage; i++)
        {
            int n = start+i;
            cells[i].gameObject.SetActive(n < list.Length);
            if (n >= list.Length) continue;
            bool earned = order?.HasHonor(n) == true;
            newSeals[i].SetActive(order?.NewHonor(n) == true);
            bool hidden = !earned && list[n].secret != null;
            cells[i].color = selectedHonor == n ? new Color32(135,86,41,32) : Color.clear;
            seals[i].Fill(n,earned);
            names[i].text = !hidden ? list[n].name : ((WorkshopOrder.Honor)n) switch
            {
                WorkshopOrder.Honor.BambooSuspect => "竹林动静",
                WorkshopOrder.Honor.Outdone => "登记乌龙",
                WorkshopOrder.Honor.Penniless => "钱袋里的事",
                _ => "村中轶事"
            };
            names[i].color = order?.SignedIndex == n ? HandbookInk.Red : earned ? PaperUI.Ink : HandbookInk.Quiet;
        }
        bool acquired = order?.HasHonor(selectedHonor) == true;
        var selected = list[selectedHonor];
        condition.text = acquired ? selected.condition : selected.secret ?? selected.condition;
        sign.gameObject.SetActive(acquired);
        signText.text = order?.SignedIndex == selectedHonor ? "取下落款" : "用作落款";
        bool another = (order?.LatestUnreadHonor(selectedHonor) ?? -1) >= 0;
        nextUnread.gameObject.SetActive(another);
        CenterButton(sign, another ? .295f : .5f);
        CenterButton(nextUnread, acquired ? .705f : .5f);
        if (pendingHonor < 0 && order?.NewHonor(selectedHonor) == true)
        {
            sealOwner = order;
            pendingHonor = selectedHonor;
            viewed = 0;
            seals[pendingHonor % PerPage].PressAt(0);
        }
    }

    static void CenterButton(Button button, float center)
    {
        var rect = (RectTransform)button.transform;
        rect.anchorMin = new Vector2(center - .177f, .01f);
        rect.anchorMax = new Vector2(center + .177f, .107f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
