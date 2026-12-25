using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
using UnityEngine;
namespace ValleyRail
{
    /// <summary>
    /// AdMob on Android only: consent first (UMP), then a top-centre banner while playing, an interstitial after a goal
    /// (at most every <see cref="InterstitialGap"/> seconds) and a rewarded ad the HUD offers when money is low.
    /// Every other platform, editor and tests included, never touches the SDK.
    /// </summary>
    public sealed class AdService : MonoBehaviour
    {
        // Development builds use Google's sample units: live ads from a test build are invalid traffic.
        static bool Test => Debug.isDebugBuild;
        static string BannerUnit => Test ? "ca-app-pub-3940256099942544/9214589741" : "ca-app-pub-2693008307172998/8660219994";
        static string InterstitialUnit => Test ? "ca-app-pub-3940256099942544/1033173712" : "ca-app-pub-2693008307172998/8707275278";
        static string RewardedUnit => Test ? "ca-app-pub-3940256099942544/5224354917" : "ca-app-pub-2693008307172998/8684270724";
        const float InterstitialGap = 180;

        public GameBootstrap app;
        bool initializing, started, bannerShown;
        BannerView banner; float bannerHeight;
        InterstitialAd interstitial; RewardedAd rewarded; bool loadingInterstitial, loadingRewarded;
        float lastInterstitial;

        public static bool Supported => Application.platform == RuntimePlatform.Android;
        public bool RewardedReady => fakeRewarded || rewarded != null && rewarded.CanShowAd();
        /// <summary>Tests only: pretend a rewarded ad is loaded and that the player watches it through.</summary>
        public bool fakeRewarded;
        /// <summary>Set by watching the 4x ad; lasts until the app closes.</summary>
        public bool FastUnlocked;
        /// <summary>4x needs an ad only while one can actually play, so no ad (offline, no consent, desktop) never blocks it.</summary>
        public bool FastLocked => !FastUnlocked && RewardedReady;
        /// <summary>Banner height in screen pixels while it is on screen, so the HUD can keep toasts below it.</summary>
        public float BannerPixels => bannerShown ? bannerHeight : 0;
        /// <summary>True where GDPR/UK rules apply: Settings must then offer a way to change ad consent.</summary>
        public bool PrivacyOptionsRequired => Supported && initializing &&
            ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
        /// <summary>Reopens Google's consent form so the player can change or withdraw their choice.</summary>
        public void ShowPrivacyOptions() => ConsentForm.ShowPrivacyOptionsForm(error =>
        {
            if (error != null)
                Debug.LogWarning("Privacy options form failed: " + error.Message);
            StartIfAllowed();
        });

        void Start()
        {
            if (!Supported || initializing)
                return;
            initializing = true;
            // Consent callbacks are queued for this executor, so it must exist before ConsentInformation.Update.
            MobileAdsEventExecutor.Initialize();
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            lastInterstitial = Time.realtimeSinceStartup;
            StartIfAllowed();
            ConsentInformation.Update(new ConsentRequestParameters(), updateError =>
            {
                if (updateError != null)
                {
                    Debug.LogWarning("Ad consent check failed: " + updateError.Message);
                    StartIfAllowed();
                    return;
                }
                ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
                {
                    if (formError != null)
                        Debug.LogWarning("Ad consent form failed: " + formError.Message);
                    StartIfAllowed();
                });
            });
        }
        void StartIfAllowed()
        {
            if (started || !ConsentInformation.CanRequestAds())
                return;
            started = true;
            // Dev builds log "RCS JSPB payload ... GoogleMobileAdsNative.Common" ~2 min later: the plugin's own caught probe for
            // its optional native-ads add-on, run after this callback. Harmless; release builds don't print it.
            MobileAds.Initialize(_ => { LoadInterstitial(); LoadRewarded(); LoadBanner(); });
        }
        void Update()
        {
            if (banner == null || bannerHeight <= 0)
                return;
            bool want = !app.InMenu && !app.MenuOpen;
            if (want == bannerShown)
                return;
            bannerShown = want;
            if (want)
                banner.Show();
            else
                banner.Hide();
        }
        void LoadBanner()
        {
            // 320x50 fits between the money panel and the pause/speed/menu buttons on a landscape phone.
            banner = new BannerView(BannerUnit, AdSize.Banner, AdPosition.Top);
            banner.OnBannerAdLoaded += () =>
            {
                bannerHeight = banner.GetHeightInPixels();
                bannerShown = true; // loading shows the view; Update hides it again in menus
            };
            banner.OnBannerAdLoadFailed += error => Debug.LogWarning("Banner ad did not load: " + error);
            banner.LoadAd(new AdRequest());
        }
        void LoadInterstitial()
        {
            if (!started || interstitial != null || loadingInterstitial)
                return;
            loadingInterstitial = true;
            InterstitialAd.Load(InterstitialUnit, new AdRequest(), (ad, error) =>
            {
                loadingInterstitial = false;
                if (error != null || ad == null)
                    Debug.LogWarning("Interstitial ad did not load: " + error);
                else
                    interstitial = ad;
            });
        }
        /// <summary>After a goal: shows the preloaded interstitial unless one played in the last few minutes.</summary>
        public void GoalBreak()
        {
            if (!started || Time.realtimeSinceStartup - lastInterstitial < InterstitialGap)
                return;
            var shown = interstitial;
            if (shown == null || !shown.CanShowAd())
            {
                shown?.Destroy();
                interstitial = null;
                LoadInterstitial();
                return;
            }
            interstitial = null;
            lastInterstitial = Time.realtimeSinceStartup;
            void Finish() { shown.Destroy(); LoadInterstitial(); }
            shown.OnAdFullScreenContentClosed += Finish;
            shown.OnAdFullScreenContentFailed += _ => Finish();
            shown.Show();
        }
        void LoadRewarded()
        {
            if (!started || rewarded != null || loadingRewarded)
                return;
            loadingRewarded = true;
            RewardedAd.Load(RewardedUnit, new AdRequest(), (ad, error) =>
            {
                loadingRewarded = false;
                if (error != null || ad == null)
                    Debug.LogWarning("Rewarded ad did not load: " + error);
                else
                    rewarded = ad;
            });
        }
        /// <summary>Plays the rewarded ad; <paramref name="earned"/> runs only if the player watched it through.</summary>
        public void ShowRewarded(Action earned)
        {
            if (fakeRewarded)
            {
                earned();
                return;
            }
            var shown = rewarded;
            if (shown == null || !shown.CanShowAd())
            {
                LoadRewarded();
                return;
            }
            rewarded = null;
            void Finish() { shown.Destroy(); LoadRewarded(); }
            shown.OnAdFullScreenContentClosed += Finish;
            shown.OnAdFullScreenContentFailed += _ => Finish();
            shown.Show(_ => earned());
        }
    }
}
