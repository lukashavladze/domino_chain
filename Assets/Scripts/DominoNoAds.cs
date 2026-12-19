using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine.Purchasing;
#endif

internal static class DominoNoAds
{
    private const string OwnedKey = "DominoChain.NoAds";
    internal static bool Owned => Application.platform == RuntimePlatform.IPhonePlayer && PlayerPrefs.GetInt(OwnedKey) == 1;

#if UNITY_IOS && !UNITY_EDITOR
    private const string ProductId = "no_ads";
    private static StoreController store;
    private static Product product;
    private static bool loading, ready, busy, deferred;
    internal static string Status { get; private set; }
    internal static string Price => product?.metadata.localizedPriceString;
    internal static bool CanBuy => ready && !Owned && !busy && !deferred &&
        product != null && product.availableToPurchase;
    internal static bool CanRestore => !busy && !loading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    internal static async void Connect()
    {
        if (loading || ready || busy) return;
        loading = true;
        Status = "Connecting to the store…";
        try
        {
            if (store == null)
            {
                store = UnityIAPServices.StoreController();
                store.OnStoreDisconnected += _ => Unavailable();
                store.OnProductsFetchFailed += _ => Unavailable();
                store.OnPurchasesFetchFailed += _ => Unavailable();
                store.OnProductsFetched += products =>
                {
                    product = products.Find(item => item.definition.id == ProductId);
                    if (product == null) Unavailable();
                    else store.FetchPurchases();
                };
                store.OnPurchasesFetched += OnPurchasesFetched;
                store.OnPurchasePending += OnPaid;
                store.OnPurchaseConfirmed += order =>
                {
                    if (order is FailedOrder failure)
                        Debug.LogWarning($"No ads purchase acknowledgement failed: {failure.FailureReason}");
                };
                store.OnPurchaseDeferred += order =>
                {
                    if (!IncludesNoAds(order)) return;
                    busy = false;
                    deferred = true;
                    Status = "Waiting for payment approval.";
                };
                store.OnPurchaseFailed += order =>
                {
                    busy = false;
                    Status = order.FailureReason == PurchaseFailureReason.UserCancelled
                        ? "" : "Purchase could not be completed.";
                    if (order.FailureReason == PurchaseFailureReason.DuplicateTransaction)
                        store.FetchPurchases();
                };
            }

            await store.Connect();
            if (loading)
                store.FetchProductsWithNoRetries(new List<ProductDefinition>
                {
                    new ProductDefinition(ProductId, ProductType.NonConsumable)
                });
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Unavailable();
        }
    }

    internal static void Buy()
    {
        if (!CanBuy) return;
        busy = true;
        Status = "Opening store checkout…";
        store.PurchaseProduct(product);
    }

    internal static void Restore()
    {
        if (!CanRestore) return;
        if (!ready)
        {
            Connect();
            return;
        }

        busy = true;
        Status = "Restoring purchases…";
        store.RestoreTransactions((success, _) =>
        {
            if (success) return; // Unity IAP fetches ownership after restoring.
            busy = false;
            Status = "Purchases could not be restored.";
        });

    }

    private static bool IncludesNoAds(Order order) =>
        order.CartOrdered.Items().Any(item => item.Product.definition.id == ProductId);

    private static void OnPaid(PendingOrder order)
    {
        if (!IncludesNoAds(order)) return;
        Grant();
        store.ConfirmPurchase(order);
    }

    private static void OnPurchasesFetched(Orders orders)
    {
        loading = false;
        ready = true;
        bool restoring = busy;
        busy = false;
        if (orders.ConfirmedOrders.Any(IncludesNoAds)) Grant();
        deferred = !Owned && orders.DeferredOrders.Any(IncludesNoAds);
        Status = deferred ? "Waiting for payment approval." :
            restoring && !Owned ? "No purchase found." : "";
    }

    private static void Grant()
    {
        if (!Owned)
        {
            PlayerPrefs.SetInt(OwnedKey, 1);
            PlayerPrefs.Save();
        }
        busy = deferred = false;
        Status = "";
    }

    private static void Unavailable()
    {
        loading = ready = busy = false;
        Status = "Store unavailable. Try again.";
    }
#else
    internal static string Status => "Available on the App Store.";
    internal static string Price => null;
    internal static bool CanBuy => false;
    internal static bool CanRestore => false;
    internal static void Connect() { }
    internal static void Buy() { }
    internal static void Restore() { }
#endif
}
