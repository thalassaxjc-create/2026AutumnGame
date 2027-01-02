using System;

namespace GamePersistence
{
    public sealed partial class SaveMenuUI
    {
        int keyFrame = -1;

        internal void AskTitleExit(Action leave)
        {
            if (IsOpen || IsBusy) return;
            Open(null, false);
            Ask("合上《归篾》？\n下次回来时，可以从上次的存档继续。", leave, true);
        }
    }
}
