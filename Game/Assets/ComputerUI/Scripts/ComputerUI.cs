using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ComputerUI : MonoBehaviour
{
    [SerializeField] Button[] tabs;
    [SerializeField] GameObject pagePanel;
    [SerializeField] GameObject orderPage;
    [SerializeField] GameObject shopPage;
    [SerializeField] TMP_Text fundsLabel;
    [SerializeField] TMP_Text timeLabel;
    [SerializeField] TMP_Text dayLabel;
    [SerializeField] ComputerOrderView orderView;

    int selectedPage = -1;
    OnlineShopPaperView shop;
    public event Action CloseRequested;

    void OnEnable()
    {
        orderView?.ClearReport();
        SelectPage(-1);
        Refresh();
    }

    void LateUpdate() => Refresh();

    void Refresh()
    {
        if (WorkshopOrder.Current == null)
        {
            fundsLabel.text = timeLabel.text = "—";
            dayLabel.text = "天数 —";
        }
        if (orderView != null)
            orderView.Refresh(WorkshopOrder.Current);
    }

    public void ShowOrders()
    {
        if (selectedPage == 0) { SelectPage(-1); return; }
        SelectPage(0);
        WorkshopOrder.Current?.ReadOrder();
        Refresh();
    }

    public void ShowShop()
    {
        if (selectedPage == 1) { SelectPage(-1); return; }
        if (shop == null) { shop = shopPage.AddComponent<OnlineShopPaperView>(); shop.Build(); }
        SelectPage(1);
    }
    public void RequestClose() => CloseRequested?.Invoke();

    void SelectPage(int page)
    {
        selectedPage = page;
        pagePanel.transform.Find("订单进度纸框")?.gameObject.SetActive(page==0);
        pagePanel.transform.Find("订单要求纸框")?.gameObject.SetActive(page==0);
        pagePanel.SetActive(page >= 0);
        orderPage.SetActive(page == 0);
        shopPage.SetActive(page == 1);
    }

    public void SetFunds(int funds) => fundsLabel.text = funds.ToString();
    public void SetTime(int hour, int minute) => timeLabel.text = $"{hour:00}:{minute:00}";
    public void SetDay(int day) => dayLabel.text = $"天数 {day:00}";
}
