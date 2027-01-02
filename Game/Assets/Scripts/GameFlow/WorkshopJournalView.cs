using System.Collections;
using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed partial class WorkshopJournalView : MonoBehaviour
{
    WorkshopJournal journal;
    GameObject page;
    RectTransform sheet;
    int openedFrame;
    SettlementExitController modal;
    TMP_Text title;
    TMP_Text notes;
    TMP_Text position;
    int textPage=1;
    RectTransform entryPage;
    RawImage photo;
    RawImage portrait;
    RectTransform photoArea;
    string lastPortrait;
    GameObject pressedSheet;
    AspectRatioFitter aspect;
    Button previous;
    Button next;
    Texture2D display;
    byte[] loadedPhoto;
    enum Section { People, Events, Skills, Works, Honors }
    Section section = Section.Events;
    bool people => section == Section.People;
    int index;
    Coroutine capture;

    List<WorkshopJournal.Entry> Entries => people ? journal.People : journal.Events;

    internal void Build(WorkshopJournal book)
    {
        journal = book;
        var modalOwner = new GameObject("手册交互");
        modalOwner.transform.SetParent(transform, false);
        modal = modalOwner.AddComponent<SettlementExitController>();
    }

    void LateUpdate()
    {
        if (WorkshopHudV2.DismissedThisFrame || GamePersistence.SaveMenuUI.ConsumesInput ||
            GamePersistence.GameSessionBootstrap.IsSwitching || FeatureTutorialOverlay.ConsumesInput) return;
        if (journal == null || SceneTransitionState.IsLoading)
            return;
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            ResolvePendingPhotos(null);
        if (capture == null && HasNewPending(journal.Unphotographed, journal.RestoredPhotos))
            capture = StartCoroutine(CaptureEventFrame());

        bool available = !SceneTransitionState.IsLoading && !GameFlowModalState.IsModalOpen &&
            WorkshopOrder.Current != null && WorkshopOrder.Current.CurrentPhase != WorkshopOrder.Phase.Opening;
        Keyboard keyboard = Keyboard.current;
        if (modal.IsSettlementActive && Time.frameCount != openedFrame &&
            (keyboard?.escapeKey.wasPressedThisFrame == true || keyboard?.nKey.wasPressedThisFrame == true ||
             SharedGameUI.PressedOutside(sheet)))
        {
            CloseBook();
            return;
        }
        if (modal.IsSettlementActive)
        {
            if (Time.frameCount != openedFrame && keyboard != null) ReadBookKeys(keyboard);
            if (Application.isFocused)
            {
                float elapsed = Mathf.Min(.10f, Time.unscaledDeltaTime);
                AdvanceHonor(elapsed);
                AdvanceSkills(elapsed);
            }
            return;
        }
        if (!available) return;
        if (keyboard != null && keyboard.nKey.wasPressedThisFrame) OpenBook();
        else if (capture != null) return;
        else if (HasNewPending(journal.Unread, journal.RestoredUnread)) OpenBook(true);
    }

    static bool HasNewPending(Queue<WorkshopJournal.Entry> queue, HashSet<WorkshopJournal.Entry> historical)
    {
        foreach (var entry in queue) if (!historical.Contains(entry)) return true;
        return false;
    }

    void ResolvePendingPhotos(byte[] jpeg)
    {
        int count = journal.Unphotographed.Count;
        for (int i = 0; i < count; i++)
        {
            var entry = journal.Unphotographed.Dequeue();
            if (journal.RestoredPhotos.Contains(entry)) journal.Unphotographed.Enqueue(entry);
            else entry.Photo = jpeg;
        }
    }

    IEnumerator CaptureEventFrame()
    {
        yield return new WaitForEndOfFrame();
        Texture2D screenshot = null;
        Texture2D reduced = null;
        RenderTexture target = null;
        RenderTexture previousTarget = RenderTexture.active;
        try
        {
            byte[] jpeg = null;
            if (!SceneTransitionState.IsLoading)
            {
                screenshot = ScreenCapture.CaptureScreenshotAsTexture();
                if (screenshot != null)
                {
                    int width = Mathf.Min(800, screenshot.width);
                    int height = Mathf.Max(1, Mathf.RoundToInt(screenshot.height * width / (float)screenshot.width));
                    target = RenderTexture.GetTemporary(width, height, 0);
                    Graphics.Blit(screenshot, target);
                    RenderTexture.active = target;
                    reduced = new Texture2D(width, height, TextureFormat.RGB24, false);
                    reduced.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    jpeg = ImageConversion.EncodeToJPG(reduced, 78);
                }
            }
            ResolvePendingPhotos(jpeg);
        }
        catch (System.Exception error)
        {
            ResolvePendingPhotos(null);
            Debug.LogWarning($"手册截图失败，文字记录仍可查看：{error.Message}", this);
        }
        finally
        {
            RenderTexture.active = previousTarget;
            if (target != null) RenderTexture.ReleaseTemporary(target);
            if (screenshot != null) Destroy(screenshot);
            if (reduced != null) Destroy(reduced);
            capture = null;
        }
    }

    // Opening the events tab manually must consume the entry actually shown.
    // Otherwise a simultaneous new seal can cause the same story to reopen on closing the book.
    void ReadNextEntry(bool newOnly)
    {
        if (!newOnly && HasNewPending(journal.Unread, journal.RestoredUnread)) newOnly = true;
        WorkshopJournal.Entry selected = null;
        int count = journal.Unread.Count;
        for (int i = 0; i < count; i++)
        {
            var entry = journal.Unread.Dequeue();
            if (selected == null && (!newOnly || !journal.RestoredUnread.Contains(entry))) selected = entry;
            else journal.Unread.Enqueue(entry);
        }
        if (selected == null) return;
        journal.RestoredUnread.Remove(selected);
        index = Mathf.Max(0, journal.Events.IndexOf(selected));
    }

    internal void OpenBook() => OpenBook(false);

    void OpenBook(bool newOnly)
    {
        if (GameFlowModalState.IsModalOpen || SceneTransitionState.IsLoading)
            return;
        if (page == null)
            BuildPage();

        var order = WorkshopOrder.Current;
        // When the player follows a notification, jump to the new impression.
        // A scripted opening still belongs to its own story entry.
        if (!newOnly && order?.NewIn(WorkshopOrder.BookMark.Honors) == true)
        {
            section = Section.Honors;
            selectedHonor = FirstHonor(order);
        }
        else if (journal.Unread.Count > 0)
        {
            section = Section.Events;
            ReadNextEntry(newOnly);
        }
        else if (order?.NewIn(WorkshopOrder.BookMark.Works) == true)
        {
            section = Section.Works;
            workIndex = LatestAlbumPage(order);
        }
        else if (order?.NewIn(WorkshopOrder.BookMark.Skills) == true)
            section = Section.Skills;
        else if (section is Section.People or Section.Events)
            index = Mathf.Max(0, Entries.Count - 1);
        openedFrame = Time.frameCount;
        eventBookmark = personBookmark = default;
        page.SetActive(true); textPage=1; RenderPage();
        modal.BeginSettlement(page);
    }

    void BuildPage()
    {
        page = WorkshopStoryUI.Panel(transform, "宣纸帘手册", new Rect(0, 0, 1, 1),
            new Color32(30, 24, 18, 209), true).gameObject;
        sheet = PaperUI.Art(page.transform,"手册素材",new Rect(.22f,.035f,.56f,.92f)).rectTransform;
        BuildBookmarks(sheet);
        entryPage = PaperUI.Region(sheet, "见闻内页", new Rect(0,0,1,1));
        photoArea=PaperUI.Region(entryPage,"截图区域",new Rect(.26f,.53f,.48f,.29f));
        photo=PaperUI.Region(photoArea,"事件截图",new Rect(0,0,1,1)).gameObject.AddComponent<RawImage>();photo.raycastTarget=false;
        aspect=photo.gameObject.AddComponent<AspectRatioFitter>();aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
        var inset = WorkshopStoryUI.Panel(photoArea, "夹入的宣纸", new Rect(.15f,.04f,.70f,.92f),
            new Color32(255,249,225,255)).rectTransform;
        pressedSheet = inset.gameObject;
        insertedLight = BindSheet(inset.GetComponent<Image>());
        insertedAction = WorkshopStoryUI.Label(inset, "夹纸迎光","迎光看  L",new Rect(.04f,.04f,.61f,.18f),
            21, WorkshopStoryUI.Wood);
        insertedTitle = WorkshopStoryUI.Label(inset, "题字", "河 湾 初 纸", new Rect(.08f,.42f,.84f,.32f),
            52, WorkshopStoryUI.Ink);
        WorkshopStoryUI.Label(inset, "落款", "艾琳  ·  手捞", new Rect(.12f,.26f,.76f,.16f),
            25, WorkshopStoryUI.Wood);
        var stamp = WorkshopStoryUI.Panel(inset, "印章", new Rect(.75f,.075f,.17f,.23f),
            new Color32(173,53,32,255));
        WorkshopStoryUI.Label(stamp.transform, "印文", "河湾\n村印", new Rect(0,0,1,1),
            32, WorkshopStoryUI.Paper, bold:true);
        inset.localRotation = Quaternion.Euler(0,0,-3);
        title=Letter(entryPage,"条目标题",new Rect(.21f,.44f,.58f,.08f),30);
        notes=PaperUI.Text(entryPage,"记录","",new Rect(.24f,.18f,.52f,.25f),24);
        notes.alignment=TextAlignmentOptions.Top;
        notes.overflowMode=TextOverflowModes.Page;notes.lineSpacing=5;
        position=PaperUI.Text(sheet,"页码","",new Rect(.33f,.124f,.34f,.05f),18);
        previous=PaperUI.Arrow(sheet,"上一页",new Rect(.207f,.122f,.072f,.054f),90,()=>Turn(-1));
        next=PaperUI.Arrow(sheet,"下一页",new Rect(.721f,.122f,.072f,.054f),-90,()=>Turn(1));
        previous.navigation = next.navigation = new Navigation { mode = Navigation.Mode.None };
        page.SetActive(false);
    }

    void Select(bool showPeople)
    {
        Browse(showPeople ? Section.People : Section.Events);
    }

    void Turn(int offset)
    {
        if (section is Section.Skills or Section.Works or Section.Honors)
        {
            TurnHandbook(offset);
            return;
        }
        notes.ForceMeshUpdate();
        int pages=Mathf.Max(1,notes.textInfo.pageCount);
        if(offset>0 && textPage<pages) {textPage++;RenderPage();return;}
        if(offset<0 && textPage>1) {textPage--;RenderPage();return;}
        if(offset>0) {
            if(index+1<Entries.Count) index++;
            else if(people && journal.Events.Count>0) {section=Section.Events;index=0;} else return;
            textPage=1;
        } else {
            if(index>0) index--;
            else if(!people && journal.People.Count>0) {section=Section.People;index=journal.People.Count-1;} else return;
            textPage=int.MaxValue;
        }
        RenderPage();
    }

    void RenderPage()
    {
        if (section == Section.Events && index>=0 && index<journal.Events.Count && journal.Unread.Count!=0)
        {
            var visible=journal.Events[index];
            int queued=journal.Unread.Count;
            for (int i=0;i<queued;i++)
            {
                var item=journal.Unread.Dequeue();
                if (item!=visible) journal.Unread.Enqueue(item);
                else journal.RestoredUnread.Remove(item);
            }
        }
        if (RenderHandbook()) return;
        int count = Entries.Count;
        var entry = count == 0 ? null : Entries[index];
        bool inserted = entry?.Title == "第五天 · 艾琳的第一张纸" &&
            WorkshopOrder.Current?.FirstPaperDestination == WorkshopOrder.PaperDestination.Journal;
        pressedSheet.SetActive(inserted);
        if (inserted)
        {
            insertedLight.Prepare(WorkshopOrder.SampleAt(WorkshopOrder.Current.SelectedSample).Pattern,WorkshopOrder.Current.HasPawPrint);
            RefreshPaper();
        }
        var image = inserted ? null : entry?.Photo;
        if (!object.ReferenceEquals(loadedPhoto, image)) ReleasePhoto();
        title.text = entry?.Title ?? (people ? "人物" : "事件");
        var text = people ? WorkshopJournal.PersonNotes(entry, WorkshopOrder.Current) : entry?.Notes;
        notes.text = text ?? (people ? "和村里人聊聊，记下初见的故事。" : "交了订单，便会在这里留下一页。");
        position.text = count == 0 ? "" : $"{(people ? "人物" : "事件")} · {index+1}/{count}";

        if (image != null && display == null)
        {
            loadedPhoto = image;
            display = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (ImageConversion.LoadImage(display, image, true))
            {
                aspect.aspectRatio = display.width / (float)display.height;
                photo.texture = display;
            }
        }
        string face = people && entry != null && photo.texture == null ? DialoguePanelV2.PortraitFor(entry.Title) : null;
        if (face != null && face != lastPortrait)
        {
            if (portrait == null) portrait = HudArtwork.Art(photoArea, face, new Rect(0,0,1,1));
            else HudArtwork.SetArt(portrait, face);
            lastPortrait = face;
        }
        if (portrait != null) portrait.gameObject.SetActive(face != null && portrait.texture != null);
        bool hasPhoto = inserted || photo.texture != null || portrait != null && portrait.gameObject.activeSelf;
        photo.gameObject.SetActive(photo.texture != null);
        float headingBottom = hasPhoto ? .44f : .75f;
        notes.rectTransform.anchorMax = new Vector2(.76f, headingBottom-.01f);
        title.rectTransform.anchorMin = new Vector2(.21f,headingBottom);
        title.rectTransform.anchorMax = new Vector2(.79f,headingBottom+.08f);
        Canvas.ForceUpdateCanvases();notes.ForceMeshUpdate();
        textPage=Mathf.Clamp(textPage,1,Mathf.Max(1,notes.textInfo.pageCount));notes.pageToDisplay=textPage;
        previous.gameObject.SetActive(textPage>1||index>0||!people&&journal.People.Count>0);
        next.gameObject.SetActive(textPage<notes.textInfo.pageCount||index+1<count||people&&journal.Events.Count>0);
    }

    void CloseBook()
    {
        // Closing on a new seal means "let me go back to the village". Keep
        // the unread story dot but don't reopen the book during a scene change.
        journal.RestoredUnread.UnionWith(journal.Unread);
        WorkshopHudV2.ConsumeDismissal();
        EndSkillGlint();
        EndHonor();
        modal.CloseAndResume();
        if (WorkshopOrder.Current?.DeliveredCount > 0) FeatureTutorialOverlay.Request(FeatureTutorialOverlay.Handbook);
        ReleasePhoto();
    }

    void ReleasePhoto()
    {
        if (photo != null)
            photo.texture = null;
        if (display != null)
            Destroy(display);
        display = null; loadedPhoto = null;
    }

    void OnDisable()
    {
        EndSkillGlint();
        EndHonor();
        if (capture != null)
            StopCoroutine(capture);
        capture = null;
        if (journal != null && !GamePersistence.GameSessionBootstrap.IsSwitching) ResolvePendingPhotos(null);
        if (modal != null && modal.IsSettlementActive)
            modal.CloseAndResume();
        ReleasePhoto();
    }
}
