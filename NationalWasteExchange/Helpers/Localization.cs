using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web;

namespace NationalWasteExchange.Helpers
{
    /// <summary>
    /// Lightweight English / Burmese (မြန်မာ) localization for the portal.
    /// - English is the default and the source keys.
    /// - Burmese translations live in the dictionary below (easy to maintain: one file, keyed by the English sentence).
    /// - Any string without a Burmese entry falls back to English so the site never breaks.
    /// - The chosen language is persisted in a cookie and survives page navigation and refreshes.
    /// Use @Localization.L("English text") inside Razor views.
    /// </summary>
    public static class Localization
    {
        public const string CookieName = "nwe_lang";
        public const string DefaultLang = "en";
        public const string MyLang = "my";

        // Language for the *current request*, set from the query string or the
        // cookie in Global.asax.
        //
        // It is stored in HttpContext.Items rather than only in a static field:
        // a static field is shared by every request in the app domain, so a
        // concurrent request (notification poll, prefetch, another browser tab)
        // could flip the language halfway through rendering and a page would
        // come out in the wrong language. The static fallback keeps the value
        // available outside a request (unit tests, background code).
        private const string ContextKey = "__nwe_lang";
        private static string _currentLang = DefaultLang;

        public static string CurrentLang
        {
            get
            {
                HttpContext context = HttpContext.Current;
                if (context != null)
                {
                    object perRequest = context.Items[ContextKey];
                    if (perRequest is string)
                    {
                        return (string)perRequest;
                    }
                }

                return _currentLang;
            }
            private set
            {
                _currentLang = value;

                HttpContext context = HttpContext.Current;
                if (context != null)
                {
                    context.Items[ContextKey] = value;
                }
            }
        }

        public static bool IsMy
        {
            get { return CurrentLang == MyLang; }
        }

        public static bool IsValid(string lang)
        {
            return lang == DefaultLang || lang == MyLang;
        }

        /// <summary>html lang attribute value.</summary>
        public static string LangTag
        {
            get { return IsMy ? "my" : "en"; }
        }

        static Localization()
        {
            CurrentLang = DefaultLang;
        }

        /// <summary>
        /// Applies the language from the "lang" query parameter (authoritative, e.g. from the
        /// switcher) or the persisted cookie, then stores the cookie for future requests.
        /// </summary>
        public static void ApplyFromRequest(HttpRequest request, HttpResponse response)
        {
            string lang = DefaultLang;

            if (request != null)
            {
                string qLang = request.QueryString["lang"];
                if (!string.IsNullOrEmpty(qLang) && IsValid(qLang))
                {
                    lang = qLang;
                }
                else
                {
                    HttpCookie cookie = request.Cookies[CookieName];
                    if (cookie != null && IsValid(cookie.Value))
                    {
                        lang = cookie.Value;
                    }
                }
            }

            CurrentLang = lang;

            // Persist the choice (only written when it differs to avoid useless Set-Cookie headers).
            if (request != null && response != null)
            {
                HttpCookie existing = request.Cookies[CookieName];
                if (existing == null || existing.Value != lang)
                {
                    var cookie = new HttpCookie(CookieName, lang)
                    {
                        HttpOnly = true,
                        // Only require HTTPS when the current request is HTTPS.
                        // Marking this unconditionally Secure makes the language
                        // switcher silently fail on plain-HTTP deployments.
                        Secure = request.IsSecureConnection,
                        Expires = DateTime.Now.AddYears(1)
                    };
                    response.Cookies.Set(cookie);
                }
            }

            // Let Razor/resources resolve the correct UI culture (dates deliberately stay en-US).
            try
            {
                CultureInfo culture;
                if (IsMy)
                {
                    culture = CultureInfo.GetCultureInfo("en-US");
                    culture.DateTimeFormat.Calendar = CultureInfo.InvariantCulture.Calendar;
                }
                else
                {
                    culture = CultureInfo.GetCultureInfo("en-US");
                }
                Thread.CurrentThread.CurrentUICulture = culture;
            }
            catch
            {
                // Never let culture setup break a request.
            }
        }

        /// <summary>
        /// Builds a link to the same page in the target language (preserves path + other query params).
        /// </summary>
        public static string SwitchUrl(string lang)
        {
            HttpRequest req = HttpContext.Current != null ? HttpContext.Current.Request : null;
            string path = "/";
            string query = string.Empty;

            if (req != null)
            {
                string raw = req.RawUrl ?? "/";
                int qIdx = raw.IndexOf('?');
                if (qIdx >= 0)
                {
                    path = raw.Substring(0, qIdx);
                    query = raw.Substring(qIdx + 1);
                }
                else
                {
                    path = raw;
                }
            }

            var qs = HttpUtility.ParseQueryString(query);
            qs["lang"] = lang;

            string url = path;
            if (qs.Count > 0)
            {
                url += "?" + qs.ToString();
            }
            return url;
        }

        /// <summary>Translate an English phrase to Burmese (falls back to English).</summary>
        public static string L(string en)
        {
            if (string.IsNullOrEmpty(en) || !IsMy)
            {
                return en;
            }

            string translated = ToMyanmar(en);
            return string.IsNullOrEmpty(translated) ? en : translated;
        }

        /// <summary>
        /// Returns the Burmese version of an English phrase regardless of the
        /// currently selected language. Returns null when no translation exists.
        /// </summary>
        public static string ToMyanmar(string en)
        {
            if (string.IsNullOrEmpty(en))
            {
                return null;
            }

            string translated;
            if (_popupMy.TryGetValue(en.Trim(), out translated))
            {
                return translated;
            }

            if (_my.TryGetValue(en.Trim(), out translated))
            {
                return translated;
            }

            return TranslateDynamic(en.Trim());
        }

        /// <summary>
        /// Renders a success / error message in the currently selected language.
        /// English mode shows English only; Myanmar mode shows Myanmar only,
        /// falling back to English when no translation is available.
        /// </summary>
        public static IHtmlString Popup(object message)
        {
            if (message == null)
            {
                return new HtmlString(string.Empty);
            }

            string en = Convert.ToString(message);
            if (string.IsNullOrWhiteSpace(en))
            {
                return new HtmlString(string.Empty);
            }

            string text = en;
            string cssClass = "bilingual-popup-en";
            string langAttribute = string.Empty;

            if (IsMy)
            {
                string my = ToMyanmar(en);
                if (!string.IsNullOrEmpty(my) && !string.Equals(my, en, StringComparison.Ordinal))
                {
                    text = my;
                    cssClass = "bilingual-popup-my";
                    langAttribute = " lang=\"my\"";
                }
            }

            string html = "<span class=\"bilingual-popup\">"
                + "<span class=\"" + cssClass + "\"" + langAttribute + ">"
                + HttpUtility.HtmlEncode(text)
                + "</span></span>";

            return new HtmlString(html);
        }

        /// <summary>
        /// Text used by native browser dialogs (confirm / alert) where HTML is
        /// not available. Returns only the currently selected language.
        /// </summary>
        public static string BilingualText(string en)
        {
            return L(en);
        }

        /// <summary>Translations for messages with runtime values (names, titles, counts).</summary>
        private static string TranslateDynamic(string en)
        {
            Match m;

            m = Regex.Match(en, @"^Reply sent to (.+) and delivered to the user's Messages inbox\.$");
            if (m.Success)
            {
                return m.Groups[1].Value + " ထံသို့ ပြန်ကြားပြီး အသုံးပြုသူ၏ စာတိုများထဲသို့ ပို့ပြီးပါပြီ။";
            }

            m = Regex.Match(en, @"^Reply sent to (.+)\.$");
            if (m.Success)
            {
                return m.Groups[1].Value + " ထံသို့ ပြန်ကြားပြီးပါပြီ။";
            }

            m = Regex.Match(en, @"^Role for (.+) updated to (.+)\.$");
            if (m.Success)
            {
                return m.Groups[1].Value + " ၏ အခန်းကဏ္ဍကို " + m.Groups[2].Value + " သို့ ပြောင်းလဲပြီးပါပြီ။";
            }

            m = Regex.Match(en, @"^Listing '(.+)' has been approved\.$");
            if (m.Success)
            {
                return "စာရင်း '" + m.Groups[1].Value + "' ကို အတည်ပြုပြီးပါပြီ။";
            }

            m = Regex.Match(en, @"^Please provide a reason for rejecting '(.+)'\.$");
            if (m.Success)
            {
                return "'" + m.Groups[1].Value + "' ကို ငြင်းပယ်ရသည့် အကြောင်းရင်း ဖြည့်ပါ။";
            }

            m = Regex.Match(en, @"^Listing '(.+)' has been rejected\.$");
            if (m.Success)
            {
                return "စာရင်း '" + m.Groups[1].Value + "' ကို ငြင်းပယ်ပြီးပါပြီ။";
            }

            m = Regex.Match(en, @"^User account successfully (Activated|Suspended)\.$");
            if (m.Success)
            {
                string status = string.Equals(m.Groups[1].Value, "Activated", StringComparison.OrdinalIgnoreCase)
                    ? "ပြန်လည်အသုံးပြုခွင့်ပြု"
                    : "ရပ်ဆိုင်း";
                return "အသုံးပြုသူအကောင့်ကို အောင်မြင်စွာ " + status + "ပြီးပါပြီ။";
            }

            m = Regex.Match(en, @"^Failed to update profile: (.*)$");
            if (m.Success)
            {
                return "ပရိုဖိုင် ပြင်ဆင်၍ မရပါ - " + m.Groups[1].Value;
            }

            m = Regex.Match(en, @"^Stock for '(.+)' updated to (.+) (.+)\.$");
            if (m.Success)
            {
                return "'" + m.Groups[1].Value + "' ၏ ပစ္စည်းပမာဏကို " + m.Groups[2].Value + " " + m.Groups[3].Value + " သို့ ပြင်ဆင်ပြီးပါပြီ။";
            }

            const string mailPrefix = "Reply was saved, but the email could not be sent";
            if (en.StartsWith(mailPrefix, StringComparison.Ordinal))
            {
                return "ပြန်ကြားချက်ကို သိမ်းဆည်းပြီးပါပြီ၊ သို့သော် အီးမေးလ် ပို့၍ မရပါ" + en.Substring(mailPrefix.Length);
            }

            return null;
        }

        // ------------------------------------------------------------
        // Burmese (မြန်မာ) translations, keyed by the ENGLISH source text.
        // Add new strings here to extend localization.
        // ------------------------------------------------------------
        private static readonly Dictionary<string, string> _my =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // === Brand / General ===
                { "Waste Material Exchange", "Waste Material Exchange" },
                { "All rights reserved.", "All rights reserved." },
                { "Waste Exchange Portal. All rights reserved.", "Waste Exchange Portal. All rights reserved." },

                // === Public navigation ===
                { "Nearby Map", "တည်နေရာ" },
                { "About Us", "ကျွန်ုပ်တို့အကြောင်း" },
                { "FAQ", "အမေးအဖြေများ" },
                { "Contact", "ဆက်သွယ်ရန်" },
                { "Profile Settings", "ပရိုဖိုင် ဆက်တင်များ" },
                { "Log Out", "ထွက်မည်" },
                { "Log In", "အကောင့်ဝင်ရန်" },
                { "Login", "အကောင့်ဝင်ရန်" },
                { "Logout", "ထွက်မည်" },
                { "Get Started", "အကောင့်ဖွင့်ရန်" },
                { "Register Here", "အကောင့်ဖွင့်ရန်" },
                { "Home", "မူလစာမျက်နှာ" },

                // === Dashboard roles / navbar ===
                { "Waste Producer", "စွန့်ပစ်ပစ္စည်း ထုတ်လုပ်သူ" },
                { "Recycler", "ပြန်လည်အသုံးပြုသူ" },
                { "Admin", "စီမံခန့်ခွဲသူ" },
                { "Profile", "ပရိုဖိုင်" },

                // === Sidebar ===
                { "Dashboard", "ဒက်ရှ်ဘုတ်" },
                { "Add Product", "ပစ္စည်း တင်ရန်" },
                { "Users & Roles", "အသုံးပြုသူများနှင့် အခန်းကဏ္ဍများ" },
                { "Listing Approvals", "စာရင်းတင် အတည်ပြုချက်များ" },
                { "Transactions", "အရောင်းအဝယ်များ" },
                { "Messages", "စာတိုများ" },
                { "Private conversations about listings and orders.", "စာရင်းများနှင့် အော်ဒါများအတွက် သီးသန့် စကားပြောခန်းများ။" },
                { "No conversations yet.", "စကားပြောခန်း မရှိသေးပါ။" },
                { "Start a conversation with the administrator by sending a message from the Contact Us form.", "ဆက်သွယ်ရန် စာမျက်နှာမှ စာတိုပေးပို့ပြီး စီမံခန့်ခွဲသူနှင့် စကားပြောခန်း စတင်ပါ။" },
                { "Message Admin", "စီမံခန့်ခွဲသူထံ စာတိုပေးပို့ရန်" },
                { "All conversations", "စကားပြောခန်းအားလုံး" },
                { "Conversation", "စကားပြောခန်း" },
                { "Related order", "ဆက်စပ်အော်ဒါ" },
                { "About", "အကြောင်း" },
                { "Say hello and start the conversation.", "မင်္ဂလာပါ ဟုဆိုပြီး စကားပြောခန်း စတင်ပါ။" },
                { "Write a message...", "စာတိုရေးရန်..." },
                { "Press Enter to send, Shift+Enter for a new line.", "ပို့ရန် Enter နှိပ်ပါ၊ စာကြောင်းအသစ်အတွက် Shift+Enter နှိပ်ပါ။" },
                { "New message", "စာတိုအသစ်" },
                { "Choose a buyer to start a conversation.", "စကားပြောခန်းစတင်ရန် ဝယ်ယူသူကို ရွေးပါ။" },
                { "No buyers yet. Once someone orders from your listings, you can start a conversation here.", "ဝယ်ယူသူ မရှိသေးပါ။ သင့်စာရင်းများမှ အော်ဒါတင်သည့်အခါ ဤနေရာတွင် စကားပြောခန်း စတင်နိုင်ပါသည်။" },
                { "order(s)", "အော်ဒါ" },
                { "Direct messages between members are not available. Please contact the administrator from the Contact page.", "အဖွဲ့ဝင်များအချင်းချင်း စကားပြောခြင်းကို ခွင့်မပြုပါ။ ကျေးဇူးပြု၍ ဆက်သွယ်ရန် စာမျက်နှာမှ စီမံခန့်ခွဲသူထံ ဆက်သွယ်ပါ။" },
                { "Conversations", "စကားပြောခန်းများ" },
                { "Message Seller", "ရောင်းချသူထံ စာတိုပေးပို့ရန်" },
                { "Start a conversation", "စကားပြောခန်း စတင်ရန်" },
                { "Choose a producer, recycler or administrator to start a conversation.", "စကားပြောခန်းစတင်ရန် ထုတ်လုပ်သူ၊ ပြန်လည်အသုံးပြုသူ သို့မဟုတ် စီမံခန့်ခွဲသူကို ရွေးပါ။" },
                { "No other users yet.", "အခြား အသုံးပြုသူ မရှိသေးပါ။" },
                { "Delete all conversations", "စကားပြောခန်းအားလုံးကို ဖျက်မည်" },
                { "Delete conversation", "စကားပြောခန်းကို ဖျက်မည်" },
                { "This permanently deletes every conversation and contact inquiry. Continue?", "စကားပြောခန်းနှင့် ဆက်သွယ်ရေးမေးခွန်း အားလုံးကို အပြီးအပိုင် ဖျက်ပစ်မည်။ ဆက်လုပ်မလား?" },
                { "This permanently deletes this conversation. Continue?", "ဤစကားပြောခန်းကို အပြီးအပိုင် ဖျက်ပစ်မည်။ ဆက်လုပ်မလား?" },
                { "Conversation deleted.", "စကားပြောခန်းကို ဖျက်ပြီးပါပြီ။" },
                { "All conversations and contact inquiries were deleted.", "စကားပြောခန်းနှင့် ဆက်သွယ်ရေးမေးခွန်း အားလုံးကို ဖျက်ပြီးပါပြီ။" },
                { "Support", "ပံ့ပိုးကူညီမှု" },
                { "Direct", "တိုက်ရိုက်" },
                { "Listing", "စာရင်း" },
                { "Send Message", "စာတိုပေးပို့ရန်" },
                { "Manage Product", "ပစ္စည်း စီမံရန်" },
                { "Business Profile", "လုပ်ငန်း ပရိုဖိုင်" },
                { "Orders", "အော်ဒါများ" },
                { "My Orders", " အော်ဒါများ" },
                { "Browse Marketplace", "ဈေးကွက် ကြည့်ရန်" },
                { "Browse Waste", "စွန့်ပစ်ပစ္စည်း ရှာရန်" },
                { "Nearby Producers", "အနီးအနားရောင်းချသူများ" },
                { "Settings", "ဆက်တင်များ" },
                { "Users", "အသုံးပြုသူများ" },
                { "Approvals", "အတည်ပြုချက်များ" },
                { "More", "နောက်ထပ်" },
                { "Browse", "ရှာဖွေရန်" },

                // === Login page ===
                { "Welcome Back", "ပြန်လည် အကောင့်ဝင်ရန်" },
              
                { "Email", "အီးမေးလ်" },
                { "Password", "စကားဝှက်" },
                { "Enter your email address", "သင့်အီးမေးလ်လိပ်စာ ထည့်ပါ" },
                { "Don't have a business account?", "အကောင့်မရှိသေးပါ?" },
                { "Invalid email or password.", "အီးမေးလ် သို့မဟုတ် စကားဝှက် မှားယွင်းနေသည်။" },
                { "Your account has been deactivated.", "သင့်အကောင့်ကို ပိတ်ထားပါသည်။" },
                { "Too many failed attempts. Please try again in a few minutes.", "မှားယွင်းသော ကြိုးစားမှုများ များနေပါသည်။ မိနစ်အနည်းငယ်အကြာတွင် ထပ်ကြိုးစားပါ။" },



                // === Register page ===
                { "Member Onboarding", "အဖွဲ့ဝင် စာရင်းသွင်းခြင်း" },
                { "Create Your Account", "အကောင့်ဖွင့်ရန်" },
                { "Join the national circular exchange network to recycle your waste or source recyclable materials. Companies provide business details; households just need personal info.", "သင့်စွန့်ပစ်ပစ္စည်းများကို ပြန်လည်အသုံးပြုရန် သို့မဟုတ် ပြန်လည်အသုံးပြုနိုင်သောပစ္စည်းများကို ရှာဖွေရန် လဲလှယ်ရေး ကွန်ရက်တွင် ပါဝင်ပါ။ ကုမ္ပဏီများသည် လုပ်ငန်းအချက်အလက်များ ဖြည့်ရပြီး အိမ်ထောင်စုများအတွက် တစ်ကိုယ်ရေး အချက်အလက်သာ လိုပါသည်။" },
                { "1. Account", "၁။ အကောင့် အချက်အလက်များ" },
                { "2. Profile & Location", "၂။ ပရိုဖိုင်နှင့် တည်နေရာ" },
                { "Full Name", "အမည်အပြည့်အစုံ" },
                { "Full name is required.", "အမည်အပြည့်အစုံ ထည့်ရန် လိုပါသည်။" },
                { "Email Address", "အီးမေးလ်လိပ်စာ" },
                { "Phone Number", "ဖုန်းနံပါတ်" },
                { "Confirm Password", "စကားဝှက် အတည်ပြုပါ" },
                { "Account Role", "အကောင့် အခန်းကဏ္ဍ" },
                { "-- Select Role --", "-- အခန်းကဏ္ဍ ရွေးပါ --" },
                { "Waste Producer (Factory/Business)", "စွန့်ပစ်ပစ္စည်း ထုတ်လုပ်သူ (စက်ရုံ/လုပ်ငန်း)" },
                { "Waste Recycler / Collector", "စွန့်ပစ်ပစ္စည်း ပြန်လည်အသုံးပြုသူ / စုဆောင်းသူ" },
                { "Home Waste Producer (Household)", "အိမ်သုံးစွန့်ပစ်ပစ္စည်း ထုတ်လုပ်သူ (အိမ်ထောင်စု)" },
                { "Business Name", "လုပ်ငန်းအမည်" },
                { "Registration Number", "မှတ်ပုံတင်နံပါတ်" },
                { "Address", "လိပ်စာ" },
                { "City", "မြို့" },
                { "Region", "တိုင်းဒေသကြီး" },
                { "Your Location", "သင့်တည်နေရာ" },
                { "Company Location", "ကုမ္ပဏီတည်နေရာ" },
                { "Click the map to pin your location. Address, City and Region auto-fill.", "သင့်တည်နေရာ မှတ်သားရန် မြေပုံကို နှိပ်ပါ။ လိပ်စာ၊ မြို့နှင့် တိုင်းဒေသကြီးများ အလိုအလျောက် ဖြည့်ပေးပါမည်။" },
                { "An account with this email already exists.", "ဤအီးမေးလ်ဖြင့် အကောင့်ရှိနှင့်ပြီးသားဖြစ်သည်။" },
                { "Home Waste Registration", "အိမ်သုံးစွန့်ပစ်ပစ္စည်း မှတ်ပုံတင်ခြင်း" },
                { "No company details needed. Just enter your name, email, phone, password and pin your home location on the map, then start listing your household waste for pickup by local recyclers.", "လုပ်ငန်းအချက်အလက်များ မလိုအပ်ပါ။ သင့်အမည်၊ အီးမေးလ်၊ ဖုန်း၊ စကားဝှက်နှင့် မြေပုံပေါ်တွင် သင့်နေအိမ်တည်နေရာ မှတ်သားပြီး အနီးအနားရှိ ပြန်လည်အသုံးပြုသူများ လာယူနိုင်ရန် အိမ်သုံးစွန့်ပစ်ပစ္စည်းများကို စတင် စာရင်းတင်နိုင်ပါသည်။" },
                { "Already registered?", "အကောင့်ရှိပြီးသားလား?" },
                { "Complete Registration", "မှတ်ပုံတင်ခြင်း ပြီးမြောက်ရန်" },
                { "John Doe", "ဥပမာ - မောင်မောင်" },
                { "corporate@company.com", "abc122@company.com" },
                { "Company Name Ltd.", "ကုမ္ပဏီ အမည်" },
                { "Industrial District", "စက်မှုဇုန်" },
                { "State / Province", "ပြည်နယ်/တိုင်း" },
                { "REG-99201", "မှတ်ပုံတင်-၉၉၂၀၁" },
                { "123 Industrial Zone Road", "စက်မှုဇုန်လမ်း ၁၂၃" },
                { "Not pinned yet. Click a spot on the map.", "တည်နေရာ မမှတ်ရသေးပါ။ မြေပုံပေါ်တွင် နေရာတစ်ခု နှိပ်ပါ။" },
                { "Please choose your account role (Waste Producer, Waste Recycler or Home Waste).", "သင့်အကောင့် အခန်းကဏ္ဍ (စွန့်ပစ်ပစ္စည်းထုတ်လုပ်သူ၊ ပြန်လည်အသုံးပြုသူ သို့မဟုတ် အိမ်သုံးစွန့်ပစ်ပစ္စည်း) ရွေးပါ။" },




                // === Register form validation messages ===
                { "Phone number is required.", "ဖုန်းနံပါတ် ထည့်ရန် လိုပါသည်။" },
                { "Phone number must be 7 to 15 digits, e.g. 098765432112 (no letters).", "ဖုန်းနံပါတ်သည် ဂဏန်း ၇ လုံးမှ ၁၅ လုံး ရှိရပါမည်။ ဥပမာ - 098765432112 (အက္ခရာမပါ)။" },
                { "Password is required.", "စကားဝှက် ထည့်ရန် လိုပါသည်။" },
                { "Password must be at least 6 characters long. Add letters and a number.", "စကားဝှက်သည် အနည်းဆုံး အက္ခရာ ၆ လုံး ရှိရပါမည်။ အက္ခရာနှင့် ဂဏန်း ထည့်ပါ။" },
                { "Password must include at least one letter and one number.", "စကားဝှက်တွင် အနည်းဆုံး အက္ခရာတစ်လုံးနှင့် ဂဏန်းတစ်လုံး ပါရမည်။" },
                { "Confirm Password is required. Retype your password.", "စကားဝှက် အတည်ပြုရန် လိုပါသည်။ သင့်စကားဝှက်ကို ပြန်ရိုက်ပါ။" },
                { "The two passwords do not match. Type the same password in both boxes.", "စကားဝှက်နှစ်ခု မတူပါ။ အကွက်နှစ်ခုလုံးတွင် တူညီသော စကားဝှက် ရိုက်ထည့်ပါ။" },
                { "Business Name is required. Enter your registered company name.", "လုပ်ငန်းအမည် ထည့်ရန် လိုပါသည်။ မှတ်ပုံတင်ထားသော ကုမ္ပဏီအမည် ဖြည့်ပါ။" },
                { "Registration Number is required. Enter the number on your company registration.", "မှတ်ပုံတင်နံပါတ် ထည့်ရန် လိုပါသည်။ သင့်ကုမ္ပဏီ မှတ်ပုံတင်စာရွက်ပေါ်ရှိ နံပါတ် ဖြည့်ပါ။" },
                { "Address is required. Type your street address, or click the map to fill it automatically.", "လိပ်စာ ထည့်ရန် လိုပါသည်။ သင့်လမ်းလိပ်စာ ရိုက်ထည့်ပါ၊ သို့မဟုတ် မြေပုံကို နှိပ်၍ အလိုအလျောက် ဖြည့်ပါ။" },
                { "City is required. Type your city or town, or click the map to fill it automatically.", "မြို့ ထည့်ရန် လိုပါသည်။ သင့်မြို့ သို့မဟုတ် ရပ်ကွက် ရိုက်ထည့်ပါ၊ သို့မဟုတ် မြေပုံကို နှိပ်၍ အလိုအလျောက် ဖြည့်ပါ။" },
                { "Region is required. Type your state / region, or click the map to fill it automatically.", "တိုင်းဒေသကြီး ထည့်ရန် လိုပါသည်။ သင့်ပြည်နယ်/တိုင်းဒေသကြီး ရိုက်ထည့်ပါ၊ သို့မဟုတ် မြေပုံကို နှိပ်၍ အလိုလျောက် ဖြည့်ပါ။" },
                { "Please pin your location on the map (click inside the map).", "မြေပုံပေါ်တွင် သင့်တည်နေရာ မှတ်သားပါ (မြေပုံအတွင်းတွင် နှိပ်ပါ)။" },
                { "Please pin your location on the map. Latitude and Longitude are required.", "မြေပုံပေါ်တွင် သင့်တည်နေရာ မှတ်သားပါ။ လတ္တီတွဒ်နှင့် လောင်ဂျီတွဒ် လိုအပ်ပါသည်။" },

                // === Marketplace / Home page ===
                { "Find and connect with waste and recyclers in your area", "သင့်ဒေသရှိ စွန့်ပစ်ပစ္စည်းများနှင့် ပြန်လည်အသုံးပြုသူများကို ရှာဖွေ ချိတ်ဆက်ပါ" },

                // === Marketplace listing cards + pagination ===
                { "In Stock", "ပစ္စည်း ရရှိနိုင်" },
                { "Out of Stock", "ပစ္စည်း ကုန်သည်" },
                { "Low Stock", "ပစ္စည်း ကျန်အားနည်း" },
                { "Location not set", "တည်နေရာ သတ်မှတ်ထားခြင်းမရှိ" },
                { "Quantity", "ပမာဏ" },
                { "Price / Unit", "တစ်ယူနစ်လျှင် ဈေး" },
                { "View Details", "အသေးစိတ် ကြည့်ရန်" },
                { "Buy Now", "ဝယ်ရန်" },
                { "Item Details Overview", "ပစ္စည်း အသေးစိတ်" },
                { "Category", "အမျိုးအစား" },
                { "Available Quantity", "ရရှိနိုင်သော ပမာဏ" },
                { "Additional Description", "နောက်ထပ် ဖော်ပြချက်" },
                { "Seller / Disposer Profile", "ရောင်းချသူ / စွန့်ပစ်သူ ပရိုဖိုင်" },
                { "Company", "လုပ်ငန်း" },
                { "Location", "တည်နေရာ" },
                { "Close", "ပိတ်မည်" },
                { "No waste material listings found matching your search.", "သင့်ရှာဖွေမှုနှင့် ကိုက်ညီသော စွန့်ပစ်ပစ္စည်းစာရင်းများ မတွေ့ပါ။" },
                { "Prev", "ရှေ့" },
                { "Next", "နောက်" },

                // === Admin listing details ===
                { "Product Details", "ပစ္စည်း အသေးစိတ်" },
                { "Listed On", "စာရင်းတင်သည့်ရက်" },
                { "Available Date", "ရရှိနိုင်မည့်ရက်" },
                { "Subtype", "အမျိုးအစားခွဲ" },
                { "Not set", "သတ်မှတ်မထားပါ" },
                { "No description provided.", "ဖော်ပြချက် မပေးထားပါ။" },

                // === Admin transaction details ===
                { "Seller", "ရောင်းချသူ" },
                { "Seller Information", "ရောင်းချသူ အချက်အလက်" },
                { "Buyer Information", "ဝယ်ယူသူ အချက်အလက်" },
                { "Order Information", "အော်ဒါ အချက်အလက်" },
                { "Order No", "အော်ဒါ အမှတ်" },
                { "Order Date", "အော်ဒါ ရက်စွဲ" },
                { "Not available", "မရရှိနိုင်ပါ" },
                { "Cancelled / Rejected", "ပယ်ဖျက်ခြင်း / ငြင်းပယ်ခြင်း" },
                { "All Statuses", "အခြေအနေ အားလုံး" },
                { "Filter by Status", "အခြေအနေဖြင့် စစ်ထုတ်ရန်" },
                { "No orders match this status.", "ဤအခြေအနေနှင့် ကိုက်ညီသော အော်ဒါ မရှိပါ။" },
                { "of", "မှ" },

                // === Home marketplace page ===
                { "Recycling and sustainable environment", "ပြန်လည်အသုံးပြုနိုင်သော ရေရှည်တည်တံ့သော ပတ်ဝန်းကျင်" },
                { "Sustainable Exchange Platform", "ရေရှည်တည်တံ့သော အရောင်းအဝယ် ပလက်ဖောင်း" },
                { "Transform Waste,", "စွန့်ပစ်ပစ္စည်းမှ" },
                { "Create Value.", "တန်ဖိုးသစ်များဖန်တီးပါ" },
                { "We help businesses find suitable markets for waste materials and create opportunities to connect directly with those who need them.", "စွန့်ပစ်ပစ္စည်းများအတွက် သင့်တော်သော ဈေးကွက်ကို ရှာဖွေပြီး လိုအပ်သူများနှင့် တိုက်ရိုက်ချိတ်ဆက်နိုင်မည့် အခွင့်အလမ်းများကို ဖန်တီးပေးပါသည်။" },
                { "Explore Marketplace", "ဈေးကွက် လေ့လာမည်" },
                { "Join the Exchange", "အကောင့်ဖွင့်ရန်" },
                { "My Dashboard", "ဒက်ရှ်ဘုတ်" },
                { "Welcome back,", "ပြန်လည် ကြိုဆိုပါသည်၊" },
                { "Producer Dashboard", "ထုတ်လုပ်သူ ဒက်ရှ်ဘုတ်" },
                { "View waste listings and manage inbound requests.", "စွန့်ပစ်ပစ္စည်းစာရင်းများကို ကြည့်ရှုပြီး ဝင်လာသော တောင်းဆိုမှုများကို စီမံပါ။" },
                { "Recycler/Customer Dashboard", "ပြန်လည်အသုံးပြုသူ/ဝယ်ယူသူ ဒက်ရှ်ဘုတ်" },
                { "Browse waste materials and submit exchange offers.", "စွန့်ပစ်ပစ္စည်းများကို ရှာဖွေကြည့်ရှုပြီး လဲလှယ်ရေးကမ်းလှမ်းချက်များ တင်သွင်းပါ။" },
                { "Find Materials", "ပစ္စည်းများ ရှာဖွေရန်" },
                { "Search the marketplace by material name, producer or location.", "ပစ္စည်းအမည်၊ ရောင်းချသူ သို့မဟုတ် တည်နေရာဖြင့် ဈေးကွက်ကို ရှာဖွေပါ။" },
                { "Search metal, wood, plastic, paper, producer, city...", "သတ္တု၊ သစ်သား၊ ပလတ်စတစ်၊ စာရွက်၊ ထုတ်လုပ်သူ၊ မြို့ စသည်ဖြင့် ရှာဖွေပါ..." },
                { "All Categories", "အမျိုးအစားအားလုံး" },
                { "Find Nearby Producers", "အနီးအနား ရောင်းချသူများ ရှာပါ" },
                { "Map", "မြေပုံ" },
                { "Available Materials", "ရရှိနိုင်သော ပစ္စည်းများ" },
                { "Discover reusable resources available through the exchange.", "ပြန်လည်အသုံးပြုနိုင်သော အရင်းအမြစ်များကို ရှာဖွေတွေ့ရှိပါ။" },

                // === Marketplace distance filter + clean popup ===
                { "Distance filter needs your sign-in", "အကွာအဝေး စစ်ထုတ်မှုအတွက် အကောင့်ဝင်ရန် လိုအပ်ပါသည်" },
                { "Sign in and add your business location to show only materials within {0} km of you.", "သင့်အနေဖြင့် {0} ကီလိုမီတာအတွင်းရှိ ပစ္စည်းများကိုသာ ပြရန် အကောင့်ဝင်ပြီး သင့်လုပ်ငန်းတည်နေရာကို ထည့်ပါ။" },
                { "Add your business location", "သင့်လုပ်ငန်း တည်နေရာ ထည့်ပါ" },
                { "Your business profile does not have a map location yet. Set your business location to filter materials by distance.", "သင့်လုပ်ငန်းပရိုဖိုင်တွင် မြေပုံတည်နေရာ မသတ်မှတ်ရသေးပါ။ အကွာအဝေးအလိုက် စစ်ထုတ်ရန် သင့်လုပ်ငန်းတည်နေရာကို သတ်မှတ်ပါ။" },
                { "Set business location", "လုပ်ငန်းတည်နေရာ သတ်မှတ်ရန်" },
                { "Sign in", "အကောင့်ဝင်ရန်" },
                { "Not now", "ယခုမလုပ်ပါ" },
                { "Showing materials within {0} km of {1}.", "{1} မှ {0} ကီလိုမီတာအတွင်းရှိ ပစ္စည်းများကို ပြသနေသည်။" },
                { "your business location", "သင့်လုပ်ငန်းတည်နေရာ" },
                { "materials", "ပစ္စည်းများ" },
                { "from", "မှ" },
                { "No materials match the current filters.", "လက်ရှိ စစ်ထုတ်မှုများနှင့် ကိုက်ညီသော ပစ္စည်းများ မတွေ့ပါ။" },
                { "km", "ကီလိုမီတာ" },
                { "Within (km)", "အတွင်း (ကီလိုမီတာ)" },

                // === Homepage featured / popular materials ===
                { "Trending Now", "ယခု ရေပန်းစားနေသော" },
                { "Popular & In-Demand Materials", "ရေပန်းစားပြီး ဝယ်လိုအားမြင့်မားသော ပစ္စည်းများ" },
                { "Automatically selected from real orders and buyer requests across the marketplace.", "ဈေးကွက်တစ်ခုလုံးရှိ တကယ့်အော်ဒါများနှင့် ဝယ်ယူသူ တောင်းဆိုမှုများမှ အလိုအလျောက် ရွေးချယ်ထားပါသည်။" },
                { "Browse all materials", "ပစ္စည်းအားလုံး ကြည့်ရန်" },
                { "Buy Requests", "ဝယ်ယူရန် တောင်းဆိုမှုများ" },
                { "Buy Request", "ဝယ်ယူရန် တောင်းဆိုမှု" },
                { "About the platform", "ပလက်ဖောင်းအကြောင်း" },
                { "Building a smarter circular economy.", "မလိုအပ်တော့တဲ့ ပစ္စည်းတွေကို အကျိုးရှိအောင် ပြန်လည်ဖန်တီးကြမယ်။" },
                { "Waste Exchange is designed to make waste exchange easier, faster and more transparent. Producers can make unused materials available, while recyclers and customers can discover resources they can reuse. By connecting these groups in one marketplace, the platform helps reduce unnecessary waste and encourages responsible resource recovery.", "Waste Material Exchange ဟာ မလိုအပ်တော့တဲ့ ပစ္စည်းတွေကို အလဟဿ မဖြစ်စေဘဲ ပြန်လည်အသုံးချနိုင်ဖို့ ဖန်တီးထားတဲ့ ပလက်ဖောင်းတစ်ခု ဖြစ်ပါတယ်။\n\nပစ္စည်းပိုနေသူတွေက ရောင်းချဖို့ ဒါမှမဟုတ် မျှဝေဖို့ တင်နိုင်ပြီး၊ လိုအပ်သူတွေကလည်း မိမိတို့ ပြန်လည်အသုံးပြုနိုင်မယ့် ပစ္စည်းတွေကို အလွယ်တကူ ရှာဖွေနိုင်ပါတယ်။\n\nဒီလိုချိတ်ဆက်ပေးခြင်းအားဖြင့် စွန့်ပစ်ပစ္စည်းတွေကို လျှော့ချနိုင်ပြီး၊ ရှိပြီးသားပစ္စည်းတွေကို အကျိုးရှိရှိ ပြန်လည်အသုံးချနိုင်မှာ ဖြစ်ပါတယ်။" },

                // === Details page ===
                { "Material Details", "ပစ္စည်း အသေးစိတ်" },
                { "Company/Name", "လုပ်ငန်း/အမည်" },
                { "Back to Home", "ပင်မစာမျက်နှာသို့ ပြန်သွားရန်" },
                { "Buy Now / Request", "ဝယ်ရန် / တောင်းဆိုပါ" },

                // === Buy Now page ===
                { "Purchase Request", "ဝယ်ယူမှု တောင်းဆိုချက်" },
                { "Purchase Request Form", "ဝယ်ယူမှု တောင်းဆိုချက် ပုံစံ" },
                { "Review the item, fill in your details and confirm your request. No payment is required now", "ပစ္စည်းကို ပြန်လည်စစ်ဆေးပါ၊ သင့်အချက်အလက်များ ဖြည့်ပြီး သင့်တောင်းဆိုချက်ကို အတည်ပြုပါ။ ယခုအချိန်တွင် ငွေပေးချေရန် မလိုပါ" },
                { "you will arrange payment after the seller accepts your order.", "ရောင်းချသူက သင့်အော်ဒါကို လက်ခံပြီးမှ ငွေပေးချေမှုကို စီစဉ်ပါလိမ့်မည်။" },
                { "Unit Price", "တစ်ယူနစ် ဈေး" },
                { "Available", "ရရှိနိုင်သည်" },
                { "Total Amount", "စုစုပေါင်း ပမာဏ" },
                { "Your Name / Company Name", "သင့်အမည် / လုပ်ငန်းအမည်" },
                { "Enter your full name", "သင့်အမည်အပြည့်အစုံ ထည့်ပါ" },
                { "Auto-filled from your profile.", "သင့်ပရိုဖိုင်မှ အလိုအလျောက် ဖြည့်ပေးပါသည်။" },
                { "Contact Phone Number", "ဆက်သွယ်ရန် ဖုန်းနံပါတ်" },
                { "Requested Quantity", "တောင်းဆိုသော ပမာဏ" },
                { "Max Available", "ရနိုင်သော အများဆုံး" },
                { "Delivery  Address", "ပို့ဆောင်မည့် လိပ်စာ" },
                { "Enter full location for delivery", "ပို့ဆောင်ရန် နေရာလိပ်စာအပြည့်အစုံ ထည့်ပါ" },
                { "Auto-filled from your business profile", "သင့်လုပ်ငန်းပရိုဖိုင်မှ အလိုအလျောက် ဖြည့်ပေးပါသည်" },
                { "edit it if this order goes somewhere else.", "ဤအော်ဒါကို အခြားနေရာသို့ ပို့ပါက ၎င်းကို တည်းဖြတ်ပါ။" },
                { "No address saved yet", "လိပ်စာ မသိမ်းရသေးပါ" },
                { "add one to your business profile", "သင့်လုပ်ငန်းပရိုဖိုင်တွင် တစ်ခု ထည့်ပါ" },
                { "Additional Notes / Message", "နောက်ထပ် မှတ်ချက် / စာတို" },
                { "Any specific instructions for seller...", "ရောင်းချသူအတွက် သတ်မှတ်ချက်များ ရှိပါက..." },
                { "Cancel", "ပယ်ဖျက်မည်" },
                { "Confirm Request", "တောင်းဆိုချက် အတည်ပြုမည်" },

                // === Nearby map page ===
                { "Use My Current Location", "ကျွန်ုပ်၏ လက်ရှိတည်နေရာကို သုံးမည်" },
                { "Max distance", "အများဆုံး အကွာအဝေး" },
                { "Any distance", "မည်သည့် အကွာအဝေးမဆို" },
                { "Enter location or city", "တည်နေရာ သို့မဟုတ် မြို့ ထည့်ပါ" },
                { "Go", "သွား" },
                { "Loading producers...", "ထုတ်လုပ်သူများ ဖွင့်နေသည်..." },
                { "No producers have set their GPS coordinates yet.", "ထုတ်လုပ်သူများက ၎င်းတို့၏ GPS သြဒိနိတ်များကို မသတ်မှတ်ရသေးပါ။" },
                { "Failed to load producers.", "ထုတ်လုပ်သူများကို ဖွင့်ရန် မအောင်မြင်ပါ။" },
                { "No producers found.", "ထုတ်လုပ်သူများ မတွေ့ပါ။" },
                { "View Profile", "ပရိုဖိုင် ကြည့်ရန်" },
                { "NEAREST", "အနီးဆုံး" },
                { "producer(s) within", "အတွင်းရှိ ထုတ်လုပ်သူ(များ)" },
                { "of your location,", "သင့်တည်နေရာ၏" },
                { "NEAREST first.", "အနီးဆုံးကို ဦးစွာပြသည်။" },
                { "producer(s) found,", "တွေ့ရှိသော ထုတ်လုပ်သူ(များ)" },
                { "Searching...", "ရှာဖွေနေသည်..." },
                { "Location not found in Myanmar.", "မြန်မာနိုင်ငံတွင် တည်နေရာ မတွေ့ပါ။" },
                { "Search failed. Try again.", "ရှာဖွေမှု မအောင်မြင်ပါ။ ထပ်ကြိုးစားပါ။" },
                { "Please log in to use \"My Current Location\".", "အသုံးပြုရန် \"ကျွန်ုပ်၏ လက်ရှိတည်နေရာ\" ဖြင့် အကောင့်ဝင်ပါ။" },
                { "Once logged in your account is shown on the map and we can centre the map on your location.", "အကောင့်ဝင်ပြီးပါက သင့်အကောင့်သည် မြေပုံပေါ်တွင် ပေါ်မည်ဖြစ်ပြီး မြေပုံကို သင့်တည်နေရာအလယ်တွင် ထားနိုင်ပါသည်။" },
                { "Log in now?", "ယခု အကောင့်ဝင်မည်လား?" },
                { "Using your business location.", "သင့်လုပ်ငန်းတည်နေရာကို အသုံးပြုနေသည်။" },
                { "My Business Location", "ကျွန်ုပ်၏ လုပ်ငန်းတည်နေရာ" },
                { "You have not set your business location yet. Set it now in your Business Profile?", "သင့်လုပ်ငန်းတည်နေရာကို မသတ်မှတ်ရသေးပါ။ ယခု သင့်လုပ်ငန်းပရိုဖိုင်တွင် သတ်မှတ်မည်လား?" },
                { "Please set your business location from your Business Profile to use \"My Current Location\".", "\"ကျွန်ုပ်၏ လက်ရှိတည်နေရာ\" ကို အသုံးပြုရန် သင့်လုပ်ငန်းပရိုဖိုင်မှ လုပ်ငန်းတည်နေရာ သတ်မှတ်ပါ။" },

                // === Producer public profile page ===
                { "Producer", "ထုတ်လုပ်သူ" },
                { "Back", "နောက်သို့" },
                { "Total Products", "စုစုပေါင်း ထုတ်ကုန်များ" },
                { "This producer has not uploaded any listings yet.", "ဤထုတ်လုပ်သူသည် စာရင်းများကို မတင်ရသေးပါ။" },

                // === About page ===
                { "Who We Are", "ကျွန်ုပ်တို့က မည်သူများလဲ" },
                { "Old materials", "ပစ္စည်းဟောင်းများကို" },
                { "useful again.", "စနစ်တကျ ပြန်လည်အသုံးပြုလိုက်ပါ။" },
                { "Waste Exchange is an online marketplace where factories, farms and workshops sell the materials they no longer need. Recyclers and manufacturers buy those materials instead of sourcing new raw material, so what would have been thrown away gets used again.", "Waste Material Exchange သည် စက်ရုံများ၊ ခြံများနှင့် အလုပ်ရုံများက ၎င်းတို့မလိုတော့သော ပစ္စည်းများကို ရောင်းချနိုင်သော အွန်လိုင်းဈေးကွက်တစ်ခုဖြစ်သည်။ ပြန်လည်အသုံးပြုသူများနှင့် ထုတ်လုပ်သူများက ဤပစ္စည်းများကို ကုန်ကြမ်းအသစ် ရှာဖွေသည့်အစား တွန်းလှံဝယ်ယူသည်။ ထို့ကြောင့် စွန့်ပစ်ခံမည့် ပစ္စည်းများကို ပြန်လည်အသုံးပြုနိုင်ပါသည်။" },
                { "Our Mission", "ကျွန်ုပ်တို့၏ ရည်မှန်းချက်" },
                { "To make it easy for a producer to sell leftover material, and for a buyer to find it. Listings show the real quantity, price, photo and location, so both sides know exactly what they are agreeing to.", "ထုတ်လုပ်သူတစ်ဦးအနေဖြင့် ကျန်နေသော ပစ္စည်းများကို ရောင်းရလွယ်ကူစေရန်နှင့် ဝယ်ယူသူတစ်ဦးအနေဖြင့် ရှာရလွယ်ကူစေရန် ရည်ရွယ်ပါသည်။ စာရင်းများတွင် တကယ့်ပမာဏ၊ ဈေး၊ ဓာတ်ပုံနှင့် တည်နေရာတို့ကို ဖော်ပြထားသောကြောင့် နှစ်ဖက်စလုံးက မည်သည့်အရာကို သဘောတူသည်ကို တိကျစွာ သိရှိနိုင်သည်။" },
                { "Our Vision", "ကျွန်ုပ်တို့၏ မျှော်မှန်းချက်" },
                { "Less material going to landfill, and more small recyclers able to find affordable input close to where they work.", "အမှိုက်ပုံသို့ ရောက်သော ပစ္စည်းများ လျှော့ချပြီး အသေးစား ပြန်လည်အသုံးပြုသူများသည် ၎င်းတို့ လုပ်ကိုင်ရာနေရာအနီးတွင် တတ်နိုင်သော ကုန်ကြမ်းများကို ရှာဖွေနိုင်စေရန် မျှော်မှန်းပါသည်။" },
                { "Open marketplace", "ပွင့်လင်းသော ဈေးကွက်" },
                { "Free to join", "အခမဲ့ ပါဝင်နိုင်" },
                { "Realtime", "တိုက်ရိုက်" },
                { "Nearby maps", "အနီးအနား မြေပုံများ" },
                { "distance", "အကွာအဝေး" },
                { "Verified", "အတည်ပြုပြီး" },
                { "Business profiles", "လုပ်ငန်း ပရိုဖိုင်များ" },
                { "listings", "စာရင်းများ" },
                { "How the platform works", "ပလက်ဖောင်း လုပ်ဆောင်ပုံ" },
                { "For Producers", "ထုတ်လုပ်သူများအတွက်" },
                { "Sellers", "ရောင်းချသူများ" },
                { "Sell leftover material instead of paying to dispose of it.", "စွန့်ပစ်ရန် ငွေပေးရမည့်အစား ကျန်နေသော ပစ္စည်းများကို ရောင်းချပါ။" },
                { "Post a listing with the material, quantity, price and photo", "ပစ္စည်း၊ ပမာဏ၊ ဈေးနှင့် ဓာတ်ပုံပါသော စာရင်းတစ်ခု တင်ပါ" },
                { "Add your real business location so nearby buyers can find you", "အနီးအနားရှိ ဝယ်ယူသူများ ရှာတွေ့နိုင်ရန် သင့်လုပ်ငန်း၏ တကယ့်တည်နေရာ ထည့်ပါ" },
                { "Accept requests, confirm payment and mark delivery as done", "တောင်းဆိုချက်များကို လက်ခံပါ၊ ငွေပေးချေမှု အတည်ပြုပြီး ပို့ဆောင်မှု ပြီးဆုံးကြောင်း မှတ်သားပါ" },
                { "For Recyclers", "ပြန်လည်အသုံးပြုသူများအတွက်" },
                { "Buyers", "ဝယ်ယူသူများ" },
                { "Buy low-cost raw material instead of new stock.", "ပစ္စည်းအသစ် မဝယ်ဘဲ ဈေးနှုန်းသက်သာသော ကုန်ကြမ်းများကို ဝယ်ယူပါ။" },
                { "Search by material, category or keyword", "ပစ္စည်း၊ အမျိုးအစား သို့မဟုတ် သော့ချက်စကားလုံးဖြင့် ရှာဖွေပါ" },
                { "Check the seller's business details before you buy", "မဝယ်မီ ရောင်းချသူ၏ လုပ်ငန်းအချက်အလက်များကို စစ်ဆေးပါ" },
                { "Request or buy, then follow the order through to delivery", "တောင်းဆိုပါ သို့မဟုတ် ဝယ်ပါ၊ ထို့နောက် အော်ဒါကို ပို့ဆောင်မှုအထိ လိုက်ကြည့်ပါ" },
                { "Why this matters", "ဤအရာသည် အဘယ်ကြောင့် အရေးပါသနည်း" },
                { "Less landfill", "အမှိုက်ပုံများ လျော့နည်းခြင်း" },
                { "Materials that would be dumped get bought and used instead.", "စွန့်ပစ်ခံရမည့် ပစ္စည်းများကို ဝယ်ယူပြီး အသုံးပြုပါသည်။" },
                { "Fair price", "တရားမျှတသော ဈေး" },
                { "Producers earn from their leftovers, and buyers pay less than new stock.", "ထုတ်လုပ်သူများက ကျန်ရှိသော ပစ္စည်းများမှ အကျိုးအမြတ် ရရှိပြီး ဝယ်ယူသူများက ပစ္စည်းအသစ်ထက် ဈေးနည်း၍ ပေးချေရသည်။" },
                { "Direct contact", "တိုက်ရိုက် ဆက်သွယ်မှု" },
                { "Buyer and seller deal with each other, without a middleman.", "ဝယ်ယူသူနှင့် ရောင်းချသူက ကြားခံမရှိဘဲ တိုက်ရိုက် ဆက်ဆံသည်။" },
                { "Ready to start trading", "ကုန်သွယ်မှု စတင်ရန် အသင့်ဖြစ်နေပြီလား" },
                { "Create a free account and post your first listing, or browse what is available now.", "အခမဲ့အကောင့် ဖန်တီးပြီး သင့်ပထမဆုံး စာရင်းကို တင်ပါ၊ သို့မဟုတ် ယခုရရှိနိုင်သော ပစ္စည်းများကို ကြည့်ရှုပါ။" },
                { "Create an account", "အကောင့် ဖန်တီးပါ" },
                { "Go to marketplace", "ဈေးကွက်သို့ သွားရန်" },

                // === FAQ page ===
                { "Frequently Asked Questions", "မကြာခဏ မေးလေ့ရှိသော မေးခွန်းများ" },
                { "Short answers to the questions we get most. If something is not covered here, send us a message from the Contact page.", "ကျွန်ုပ်တို့ အများဆုံး ရရှိသော မေးခွန်းများအတွက် တိုတောင်းသော အဖြေများ။ ဤနေရာတွင် မပါဝင်ပါက ဆက်သွယ်ရန် စာမျက်နှာမှ စာတစ်စောင် ပို့ပါ။" },
                { "Using the platform", "ပလက်ဖောင်း အသုံးပြုခြင်း" },
                { "What is Waste Exchange", "စွန့်ပစ်ပစ္စည်းလဲလှယ်ရေးဆိုတာ ဘာလဲ" },
                { "It is a marketplace where factories, farms and workshops sell materials they no longer need, and recyclers or manufacturers buy them instead of buying new raw material. Everything is listed with a quantity, price, photo and location.", "၎င်းသည် စက်ရုံများ၊ ခြံများနှင့် အလုပ်ရုံများက ၎င်းတို့မလိုတော့သော ပစ္စည်းများကို ရောင်းချပြီး ပြန်လည်အသုံးပြုသူများ သို့မဟုတ် ထုတ်လုပ်သူများက ကုန်ကြမ်းအသစ် ဝယ်ယူမည့်အစား ဝယ်ယူသော ဈေးကွက်တစ်ခုဖြစ်သည်။ အရာအားလုံးကို ပမာဏ၊ ဈေး၊ ဓာတ်ပုံနှင့် တည်နေရာဖြင့် ဖော်ပြထားသည်။" },
                { "Do I need to pay to join", "ပါဝင်ရန် ငွေပေးရမလား" },
                { "No. Creating an account and posting a listing are free. You only deal with prices when you buy or sell material.", "မလိုပါ။ အကောင့်ဖန်တီးခြင်းနှင့် စာရင်းတင်ခြင်းသည် အခမဲ့ဖြစ်သည်။ ပစ္စည်း ဝယ်ခြင်း သို့မဟုတ် ရောင်းချချိန်တွင်သာ ငွေကြေးနှင့် ဆက်ဆံရပါသည်။" },
                { "How do I post a listing", "စာရင်းတစ်ခုကို မည်သို့ တင်ရမလဲ" },
                { "Sign in as a producer, open your dashboard and add a new listing. Fill in the material, category, quantity, unit, price per unit and description, then add a clear photo of the material. An admin reviews the listing before it appears in the marketplace.", "ထုတ်လုပ်သူအဖြစ် အကောင့်ဝင်ပြီး သင့်ဒက်ရှ်ဘုတ်ကို ဖွင့်ကာ စာရင်းအသစ် ထည့်ပါ။ ပစ္စည်း၊ အမျိုးအစား၊ ပမာဏ၊ ယူနစ်၊ တစ်ယူနစ်ဈေးနှင့် ဖော်ပြချက်ကို ဖြည့်ပြီး ပစ္စည်း၏ ရှင်းလင်းသော ဓာတ်ပုံ ထည့်ပါ။ ဈေးကွက်တွင် မပေါ်မီ အက်ဒမင်က စာရင်းကို ပြန်လည်သုံးသပ်ပါသည်။" },
                { "How do I find material near me", "ကျွန်ုပ်အနီးရှိ ပစ္စည်းများကို မည်သို့ ရှာရမလဲ" },
                { "Use the search bar and category filter on the home page, or open the Nearby Map to see sellers plotted by their real business location. Each listing also links to the seller's profile.", "ပင်မစာမျက်နှာရှိ ရှာဖွေရေး ဘားနှင့် အမျိုးအစား စစ်ထုတ်မှုကို သုံးပါ၊ သို့မဟုတ် ရောင်းချသူများ၏ တကယ့် လုပ်ငန်းတည်နေရာများကို မြင်နိုင်ရန် အနီးအနား မြေပုံကို ဖွင့်ပါ။ စာရင်းတစ်ခုစီသည် ရောင်းချသူ၏ ပရိုဖိုင်သို့လည်း ချိတ်ဆက်ထားသည်။" },
                { "Orders and payment", "အော်ဒါများနှင့် ငွေပေးချေမှု" },
                { "How does buying work", "ဝယ်ယူခြင်းသည် မည်သို့ အလုပ်လုပ်သနည်း" },
                { "Open the listing and use View Details to check the quantity and description. You can send a request with the quantity you need, or use Buy Now. The seller then confirms the order and the delivery.", "စာရင်းကို ဖွင့်ပြီး ပမာဏနှင့် ဖော်ပြချက်ကို စစ်ဆေးရန် အသေးစိတ်ကြည့်ရန် ကို သုံးပါ။ သင်လိုအပ်သော ပမာဏဖြင့် တောင်းဆိုချက် ပို့နိုင်သည် သို့မဟုတ် ယခုဝယ်ပါ ကို သုံးပါ။ ထို့နောက် ရောင်းချသူက အော်ဒါနှင့် ပို့ဆောင်မှုကို အတည်ပြုသည်။" },
                { "Which payment methods are supported", "မည်သည့် ငွေပေးချေမှုနည်းလမ်းများကို ပံ့ပိုးပေးသနည်း" },
                { "You choose the payment method when you place the order, and the seller confirms it on their side. Once the payment is marked as paid, you can upload the receipt and follow the delivery status.", "အော်ဒါ တင်သည့်အခါ ငွေပေးချေမှုနည်းလမ်းကို သင်ရွေးချယ်ပြီး ရောင်းချသူက ၎င်းတို့ဘက်မှ အတည်ပြုသည်။ ငွေပေးချေမှုကို ပေးပြီးအဖြစ် မှတ်သားသည်နှင့် အသုံးစရိတ်ပြေစာကို ပို့ပြီး ပို့ဆောင်မှု အခြေအနေကို လိုက်ကြည့်နိုင်သည်။" },
                { "Can I change or cancel an order", "အော်ဒါကို ပြောင်းလဲ သို့မဟုတ် ပယ်ဖျက်နိုင်ပါသလား" },
                { "Orders can be changed or cancelled while they are still pending. After the seller has confirmed the order or payment has been made, contact the seller directly through the order page.", "အော်ဒါများကို ဆိုင်းငံ့နေချိန်တွင် ပြောင်းလဲ သို့မဟုတ် ပယ်ဖျက်နိုင်သည်။ ရောင်းချသူက အော်ဒါ အတည်ပြုပြီး သို့မဟုတ် ငွေပေးချေပြီးနောက်တွင် အော်ဒါ စာမျက်နှာမှတစ်ဆင့် ရောင်းချသူကို တိုက်ရိုက် ဆက်သွယ်ပါ။" },
                { "Listings and accounts", "စာရင်းများနှင့် အကောင့်များ" },
                { "Why is my listing not showing yet", "ကျွန်ုပ်၏ စာရင်းသည် အဘယ်ကြောင့် မပေါ်သေးသနည်း" },
                { "Every new listing is checked by an admin first. While it is pending you can see it on your dashboard, and it moves into the marketplace once it is approved. Listings are also hidden automatically when the quantity reaches zero.", "စာရင်းအသစ်တိုင်းကို အက်ဒမင်က ဦးစွာ စစ်ဆေးသည်။ ဆိုင်းငံ့နေစဉ် သင့်ဒက်ရှ်ဘုတ်တွင် မြင်နိုင်ပြီး အတည်ပြုပြီးသည်နှင့် ဈေးကွက်သို့ ရောက်ရှိသည်။ ပမာဏ သုညရောက်သည့်အခါ စာရင်းများကို အလိုအလျောက် ဝှက်ထားသည်။" },
                { "What details should my business profile have", "ကျွန်ုပ်၏ လုပ်ငန်းပရိုဖိုင်တွင် မည်သည့်အချက်အလက်များ ထည့်သင့်သနည်း" },
                { "Business name, address, city, region and contact number. Adding your location on the map helps nearby buyers find you, and the profile is what buyers check before they send a request.", "လုပ်ငန်းအမည်၊ လိပ်စာ၊ မြို့၊ တိုင်းဒေသကြီးနှင့် ဆက်သွယ်ရန် နံပါတ်။ မြေပုံပေါ်တွင် သင့်တည်နေရာ ထည့်ခြင်းက အနီးအနားရှိ ဝယ်ယူသူများ ရှာတွေ့နိုင်စေပြီး ဝယ်ယူသူများက တောင်းဆိုချက် ပို့မီ ဤပရိုဖိုင်ကို စစ်ဆေးသည်။" },
                { "Can anyone post any material", "မည်သူမဆို မည်သည့်ပစ္စည်းမဆို တင်နိုင်ပါသလား" },
                { "Only recycled or reusable materials are allowed, in the categories we support: plastic, paper, wood, textile, agricultural, organic and metal. Hazardous or restricted waste cannot be listed.", "ကျွန်ုပ်တို့ ပံ့ပိုးသည့် အမျိုးအစားများဖြစ်သော ပလတ်စတစ်၊ စာရွက်၊ သစ်သား၊ အထည်၊ စိုက်ပျိုးရေး၊ အော်ဂဲနစ်နှင့် သတ္တုများ၌ ပြန်လည်အသုံးပြုနိုင်သော ပစ္စည်းများသာ ခွင့်ပြုသည်။ အန္တရာယ်ရှိသော သို့မဟုတ် ကန့်သတ်ထားသော စွန့်ပစ်ပစ္စည်းများကို တင်ခွင့်မပြုပါ။" },
                { "Ask a question", "မေးခွန်း မေးရန်" },

                // === Contact page ===
                { "Contact Us", "ကျွန်ုပ်တို့ကို ဆက်သွယ်ပါ" },
                { "We Are Here to Help", "ကျွန်ုပ်တို့သည် ကူညီရန် အသင့်ရှိနေပါသည်" },
                { "Have a question", "မေးခွန်း ရှိပါသလား" },
               
                { "Whether it is an account issue, a listing question, or an idea for making the exchange better — we read every message and reply personally. Reach out any time.", "အကောင့်ပြဿနာ၊ စာရင်းမေးခွန်း သို့မဟုတ် လဲလှယ်ရေးကို ပိုမိုကောင်းမွန်အောင် ပြုလုပ်ရန် အကြံဥာဏ်ဖြစ်စေ — ကျွန်ုပ်တို့သည် စာတိုင်းကို ဖတ်ပြီး ကိုယ်တိုင် ပြန်ကြားပါသည်။ အချိန်မရွေး ဆက်သွယ်ပါ။" },
                { "Get in touch", "ဆက်သွယ်ရန်" },
                { "Office Address", "ရုံးလိပ်စာ" },
                { "Plot 45, Industrial Zone Road,", "စက်မှုဇုန်လမ်း၊ မြေကွက် ၄၅၊" },
                { "Yangon, Myanmar", "ရန်ကုန်၊ မြန်မာ" },
                { "Phone", "ဖုန်း" },
                { "Operating Hours", "လုပ်ငန်းချိန်" },
                { "Monday – Friday", "တနင်္လာမှ သောကြာ" },
                { "9:00 AM – 5:00 PM", "နံနက် ၉:၀၀ မှ ညနေ ၅:၀၀" },
                { "Quick topics", "အမြန် အကြောင်းအရာများ" },
                { "Account access", "အကောင့် ဝင်ရောက်မှု" },
                { "Listing approval", "စာရင်းတင် အတည်ပြုချက်" },
                { "Order", "အော်ဒါ" },
                { "payment", "ငွေပေးချေမှု" },
                { "Map location", "မြေပုံ တည်နေရာ" },
                { "Become a partner", "မိတ်ဖက် ဖြစ်လာရန်" },
                { "Report a bug", "ချွတ်ယွင်းချက် သတင်းပို့ရန်" },
                { "Send us a message", "ကျွန်ုပ်တို့ထံ စာပို့ရန်" },
                { "Fill in the form and we will get back to you as soon as possible.", "အချက်အလက်ဖြည့်ပါ၊ ကျွန်ုပ်တို့သည် အမြန်ဆုံး ပြန်လည် ဆက်သွယ်ပါမည်။" },
                { "Your Name", "သင့်အမည်" },
                { "Email / Phone", "အီးမေးလ် / ဖုန်း" },
                { "Enter your contact email or phone", "သင့်ဆက်သွယ်ရန် အီးမေးလ် သို့မဟုတ် ဖုန်း ထည့်ပါ" },
                { "Subject", "အကြောင်းအရာ" },
                { "e.g., Account issue, Listing question", "ဥပမာ - အကောင့်ပြဿနာ၊ စာရင်းမေးခွန်း" },
                { "Write your message here...", "သင့်စာတိုကို ဤနေရာတွင် ရေးပါ..." },
                { "Submit Message", "စာတို ပို့ရန်" },
                { "Prefer quick answers", "အမြန်အဖြေများ လိုချင်ပါသလား" },
                { "Try the", "ကြည့်ရန်" },
                { "About page", "အကြောင်း စာမျက်နှာ" },
                { "or visit", "သို့မဟုတ် သွားရောက် ကြည့်ရန်" },
                { "the Marketplace", "ဈေးကွက်" },
                { "Message sent successfully! We will get back to you soon.", "စာတို အောင်မြင်စွာ ပို့ပြီးပါပြီ။ မကြာမီ ပြန်လည် ဆက်သွယ်ပါမည်။" },
                { "Something went wrong. Please try again.", "တစ်စုံတစ်ရာ မှားယွင်းသွားပါသည်။ ထပ်ကြိုးစားပါ။" },
                { "Sending...", "ပို့ဆောင်နေသည်..." },
                { "Failed to send.", "ပို့ရန် မအောင်မြင်ပါ။" },

                // === WasteProducer dashboard ===
                { "Waste Producer Dashboard", "စွန့်ပစ်ပစ္စည်း ထုတ်လုပ်သူ ဒက်ရှ်ဘုတ်" },
                { "Add Your First Product", "သင့်ပထမဆုံး ထုတ်ကုန် ထည့်ပါ" },
                { "Approved Products", "အတည်ပြုပြီး ထုတ်ကုန်များ" },
                { "Pending Products", "ဆိုင်းငံ့ထားသော ထုတ်ကုန်များ" },
                { "Post New Material Listing", "ပစ္စည်းစာရင်းအသစ် တင်ရန်" },
                { "Post New Waste Listing", "စွန့်ပစ်ပစ္စည်းစာရင်းအသစ် တင်ရန်" },
                { "List new recyclable waste available for collection", "စုဆောင်းရန်ရှိသော ပြန်လည်အသုံးပြုနိုင်သည့် စွန့်ပစ်ပစ္စည်းအသစ် စာရင်းတင်ပါ" },
                { "No waste listings found", "စွန့်ပစ်ပစ္စည်းစာရင်းများ မတွေ့ပါ" },
                { "View, update, or track your created waste listings", "သင့်ဖန်တီးထားသော စွန့်ပစ်ပစ္စည်းစာရင်းများကို ကြည့်ရှု၊ ပြင်ဆင်ပြီး စောင့်ကြည့်ပါ" },
                { "Search listings...", "စာရင်းများ ရှာဖွေပါ..." },
                { "New Listing", "စာရင်းအသစ်" },
                { "Edit Listing", "စာရင်း ပြင်ဆင်ရန်" },
                { "Delete Listing", "စာရင်း ဖျက်ရန်" },
                { "Are you sure you want to delete this listing", "ဤစာရင်းကို ဖျက်မည်မှာ သေချာပါသလား" },
                { "Stock will be returned to your listing", "ပစ္စည်းပမာဏသည် သင့်စာရင်းသို့ ပြန်ရောက်ပါမည်" },
                { "Listing Title", "စာရင်း ခေါင်းစဉ်" },
                { "Waste Category", "စွန့်ပစ်ပစ္စည်း အမျိုးအစား" },
                { "Select Category", "အမျိုးအစား ရွေးပါ" },
                { "Select Unit", "ယူနစ် ရွေးပါ" },
                { "-- Select Category --", "-- အမျိုးအစား ရွေးပါ --" },
                { "-- Select Unit --", "-- ယူနစ် ရွေးပါ --" },
                { "-- Select Waste Category --", "-- စွန့်ပစ်ပစ္စည်း အမျိုးအစား ရွေးပါ --" },
                { "Type new category name (e.g., Rubber, Glass, E-Waste)", "အမျိုးအစားအမည်သစ် ရိုက်ထည့်ပါ (ဥပမာ - ရော်ဘာ၊ ဖန်၊ အီး-ဝေ့စ်)" },
                { "Create New Category", "အမျိုးအစားအသစ် ဖန်တီးရန်" },
                { "Plastic", "ပလတ်စတစ်" },
                { "Paper", "စက္ကူ" },
                { "Wood", "သစ်သား" },
                { "Textile", "အထည်အလိပ်" },
                { "Agricultural", "စိုက်ပျိုးရေး" },
                { "Organic", "အော်ဂဲနစ်" },
                { "Metal", "သတ္တု" },
                { "Glass", "ဖန်" },
                { "E-Waste", "အီး-ဝေ့စ်" },
                { "Type new unit (e.g., carton, drum)", "ယူနစ်အသစ် ရိုက်ထည့်ပါ (ဥပမာ - သေတ္တာ၊ စည်)" },
                { "Provide clear details about the waste material or secondary resource you want to offer", "သင်ရောင်းချလိုသော စွန့်ပစ်ပစ္စည်း သို့မဟုတ် ဒုတိယအရင်းအမြစ်အကြောင်း ရှင်းလင်းစွာ ဖော်ပြပါ" },
                { "Provide additional details about the waste listing...", "စွန့်ပစ်ပစ္စည်းစာရင်းအကြောင်း ထပ်ဆောင်း အချက်အလက်များ ဖြည့်ပါ..." },
                { "Special handling rules, material conditions...", "အထူး ကိုင်တွယ်ရန် စည်းမျဉ်းများ၊ ပစ္စည်း အခြေအနေများ..." },
                { "Upload a JPG, PNG, GIF, WEBP or BMP image up to 5 MB", "JPG၊ PNG၊ GIF၊ WEBP သို့မဟုတ် BMP ပုံ 5 MB အထိ တင်ပါ" },
                { "Upload a JPG, PNG, GIF, WEBP or BMP image up to 5 MB.", "JPG၊ PNG၊ GIF၊ WEBP သို့မဟုတ် BMP ပုံ 5 MB အထိ တင်ပါ။" },
                { "Upload a new image to replace the existing one", "လက်ရှိပုံကို အစားထိုးရန် ပုံအသစ် တင်ပါ" },
                { "Popular", "လူကြိုက်များ" },
                { "Submit Listing", "စာရင်း တင်သွင်းပါ" },
                { "Update the details of your waste listing", "သင့်စွန့်ပစ်ပစ္စည်းစာရင်း၏ အချက်အလက်များကို ပြင်ဆင်ပါ" },
                { "Save Changes", "အပြောင်းအလဲများ သိမ်းပါ" },
                { "Publish Listing", "စာရင်း ထုတ်ဝေပါ" },
                { "Untitled Request", "ခေါင်းစဉ်မဲ့ တောင်းဆိုချက်" },
                { "Items", "ပစ္စည်းများ" },
                { "Waste Listing Details", "စွန့်ပစ်ပစ္စည်း စာရင်းအသေးစိတ်" },
                { "Product", "အမျိုးအမည်" },
                { "Product Image", "ထုတ်ကုန်ပုံ" },
                { "Qty", "ပမာဏ" },
                { "Image", "ပုံ" },
                { "Title", "ခေါင်းစဉ်" },
                { "Price", "ဈေး" },
                { "Max file size", "ဖိုင်အရွယ်အစား အများဆုံး" },
                { "e.g. Scrap Paper & Cardboard", "ဥပမာ - စာရွက်အဟောင်းနှင့် ကတ်ထူစာ" },
                { "e.g., Bulk Industrial Scrap Metal", "ဥပမာ - အမြောက်အများ စက်မှုသတ္တုအဟောင်း" },
                { "e.g., Sorted Recyclable Cardboard Bales", "ဥပမာ - ခွဲစဉ်းပြီး ပြန်လည်အသုံးပြုနိုင်သော ကတ်ထူစာအထုပ်များ" },
                { "Current stock level", "လက်ရှိ ပစ္စည်းပမာဏ" },
                { "Paying.", "ငွေပေးချေနေသည်။" },
                { "Payment Received", "ငွေပေးချေမှု ရရှိပြီး" },

                // === Order statuses & actions (shared) ===
                { "Pending", "ဆိုင်းငံ့" },
                { "Accepted", "လက်ခံပြီး" },
                { "Approved", "အတည်ပြုပြီး" },
                { "Rejected", "ငြင်းပယ်ပြီး" },
                { "Completed", "ပြီးစီး" },
                { "Cancelled", "ပယ်ဖျက်ပြီး" },
                { "Expired", "သက်တမ်းကုန်ဆုံး" },
                { "No action needed", "လုပ်ဆောင်ချက် မလိုအပ်ပါ" },
                { "Delivered", "ပို့ဆောင်ပြီး" },
                { "Paid", "ငွေပေးပြီး" },
                { "Unpaid", "ငွေမပေးရသေး" },
                { "Awaiting payment", "ငွေပေးချေမှု စောင့်ဆိုင်းနေ" },
                { "Received", "ရရှိပြီး" },
                { "Accept", "လက်ခံရန်" },
                { "Accept this order", "ဤအော်ဒါကို လက်ခံပါ" },
                { "Reject", "ငြင်းပယ်ရန်" },
                { "Reject this order", "ဤအော်ဒါကို ငြင်းပယ်ပါ" },
                { "Rejected reason", "ငြင်းပယ်ရသည့် အကြောင်းရင်း" },
                { "Order Completed", "အော်ဒါ ပြီးစီးသည်" },
                { "Deliver to Complete", "ပို့ဆောင်ပြီး ပြီးမြောက်ရန်" },
                { "Mark Delivered", "ပို့ဆောင်ပြီးအဖြစ် မှတ်သားပါ" },
                { "Confirm you have delivered this waste", "ဤစွန့်ပစ်ပစ္စည်းကို ပို့ဆောင်ပြီးကြောင်း အတည်ပြုပါ" },
                { "Waiting for buyer to confirm receipt", "ဝယ်ယူသူ လက်ခံရရှိကြောင်း အတည်ပြုရန် စောင့်ဆိုင်းနေ" },
                { "The buyer still has to confirm receipt", "ဝယ်ယူသူ လက်ခံရရှိကြောင်း အတည်ပြုရန် ကျန်သေးသည်" },
                { "Money Received", "ငွေ ရရှိပြီး" },
                { "Have you received the money", "ငွေကို လက်ခံရရှိပြီးပြီလား" },
                { "Confirm this payment", "ဤငွေပေးချေမှုကို အတည်ပြုပါ" },
                { "View Receipt", "ပြေစာ ကြည့်ရန်" },
                { "Action", "လုပ်ဆောင်ချက်" },
                { "Actions", "လုပ်ဆောင်ချက်များ" },
                { "Buyer", "ဝယ်ယူသူ" },
                { "Date", "ရက်စွဲ" },
                { "Method", "နည်းလမ်း" },
                { "Amount", "ပမာဏ" },
                { "Status", "အခြေအနေ" },
                { "Notes", "မှတ်ချက်များ" },
                { "Additional Note", "ထပ်ဆောင်း မှတ်ချက်" },
                { "Name", "အမည်" },
                { "Item Name", "ပစ္စည်း အမည်" },
                { "By", "မှ" },
                { "Performed By", "ဆောင်ရွက်သူ" },
                { "Orders received across all your listings", "သင့်စာရင်းအားလုံးရှိ ရရှိသော အော်ဒါများ" },
                { "No orders received yet", "အော်ဒါများ မရရှိသေးပါ" },
                { "View All", "အားလုံး ကြည့်ရန်" },
                { "All orders and transactions placed on your products", "သင့်ထုတ်ကုန်များပေါ်တွင် တင်ထားသော အော်ဒါများနှင့် ငွေကြေးအရောင်းအဝယ်များအားလုံး" },
                { "Recent Activity", "လတ်တလော လုပ်ဆောင်ချက်များ" },
                { "Recent History", "လတ်တလော မှတ်တမ်း" },
                { "Clear", "ရှင်းလင်းရန်" },
                { "No recent activity found", "လတ်တလော လုပ်ဆောင်ချက်များ မတွေ့ပါ" },
                { "Activity History", "လုပ်ဆောင်ချက် မှတ်တမ်း" },
                { "No activity found yet", "လုပ်ဆောင်ချက် မှတ်တမ်း မရှိသေးပါ" },

                // === Producer dashboard: Sales & Income Analytics ===
                { "Sales & Income Analytics", "အရောင်းနှင့် ဝင်ငွေ ခွဲခြမ်းစိတ်ဖြာမှု" },
                { "Track orders and income from your paid or completed orders.", "ပေးချေပြီး သို့မဟုတ် ပြီးစီးသော အော်ဒါများမှ အော်ဒါနှင့် ဝင်ငွေကို ကြည့်ရှုပါ။" },
                { "Analytics time filter", "ခွဲခြမ်းစိတ်ဖြာမှု ကာလ စစ်ထုတ်မှု" },
                { "Analytics chart type", "ခွဲခြမ်းစိတ်ဖြာမှု ဇယား အမျိုးအစား" },
                { "Sales and income analytics chart", "အရောင်းနှင့် ဝင်ငွေ ခွဲခြမ်းစိတ်ဖြာမှု ဇယား" },
                { "Order History", "အော်ဒါ မှတ်တမ်း" },
                { "Income History", "ဝင်ငွေ မှတ်တမ်း" },
                { "Daily Income", "နေ့စဉ် ဝင်ငွေ" },
                { "Monthly Income", "လစဉ် ဝင်ငွေ" },
                { "7 Days", "၇ ရက်" },
                { "Monthly", "လစဉ်" },
                { "Yearly", "နှစ်စဉ်" },
                { "Total Income", "စုစုပေါင်း ဝင်ငွေ" },
                { "Income (MMK)", "ဝင်ငွေ (ကျပ်)" },
                { "MMK", "ကျပ်" },
                { "No orders in this period yet.", "ဤကာလအတွင်း အော်ဒါ မရှိသေးပါ။" },
                { "No paid or completed orders in this period yet.", "ဤကာလအတွင်း ပေးချေပြီး သို့မဟုတ် ပြီးစီးသော အော်ဒါ မရှိသေးပါ။" },
                { "Unable to load analytics right now. Please try again.", "ယခု ခွဲခြမ်းစိတ်ဖြာမှုကို ဖွင့်၍ မရပါ။ ထပ်မံ ကြိုးစားပါ။" },
                { "Analytics", "ခွဲခြမ်းစိတ်ဖြာမှု" },
                { "Orders placed for the last 7 days", "ပြီးခဲ့သည့် ၇ ရက်အတွင်း တင်ထားသော အော်ဒါများ" },
                { "the last 7 days", "ပြီးခဲ့သည့် ၇ ရက်" },
                { "the last 30 days", "ပြီးခဲ့သည့် ၃၀ ရက်" },
                { "the last 7 months", "ပြီးခဲ့သည့် ၇ လ" },
                { "the last 12 months", "ပြီးခဲ့သည့် ၁၂ လ" },
                { "the last 5 years", "ပြီးခဲ့သည့် ၅ နှစ်" },
                { "this year", "ယခုနှစ်" },
                { "Cumulative paid income", "ပေးချေပြီး ဝင်ငွေ စုစုပေါင်း" },
                { "Daily revenue", "နေ့စဉ် ဝင်ငွေ" },
                { "Monthly revenue", "လစဉ် ဝင်ငွေ" },
                { "Orders placed", "တင်ထားသော အော်ဒါများ" },
                { "days", "ရက်" },
                { "months", "လ" },

                // === Business profile (both roles) ===
                { "Business Information", "လုပ်ငန်း အချက်အလက်များ" },
                { "Registration ID", "မှတ်ပုံတင် နံပါတ်" },
                { "Address (Street)", "လိပ်စာ (လမ်း)" },
                { "City / Town", "မြို့" },
                { "City, Zip Code", "မြို့၊ စာပို့သင်္ကေတ" },
                { "Region / State / Division", "တိုင်းဒေသကြီး / ပြည်နယ်" },
                { "Contact Person", "ဆက်သွယ်ရန် အမည်အပြည့်အစုံ" },
                { "Used on the Nearby Map so recyclers can find you", "ပြန်လည်အသုံးပြုသူများ ရှာတွေ့နိုင်ရန် အနီးအနား မြေပုံတွင် အသုံးပြုသည်" },
                { "Location Zone", "တည်နေရာ ဇုန်" },
                { "Find on Map", "မြေပုံပေါ်တွင် ရှာပါ" },
                { "e.g., Industrial Zone B", "ဥပမာ - စက်မှုဇုန် B" },
                { "Profile Picture", "ပရိုဖိုင် ဓာတ်ပုံ" },
                { "Upload Photo", "ဓာတ်ပုံ တင်ပါ" },
                { "Save Business Profile", "လုပ်ငန်းပရိုဖိုင် သိမ်းပါ" },
                { "Save Profile", "ပရိုဖိုင် သိမ်းပါ" },
                { "View and edit your registered business information shown to other parties", "အခြားသူများအား ပြသထားသော သင့်မှတ်ပုံတင်ထားသည့် လုပ်ငန်းအချက်အလက်များကို ကြည့်ရှု၊ တည်းဖြတ်ပါ" },
                { "View and edit your registered business information shown to other parties.", "အခြားသူများအား ပြသထားသော သင့်မှတ်ပုံတင်ထားသည့် လုပ်ငန်းအချက်အလက်များကို ကြည့်ရှု၊ တည်းဖြတ်ပါ။" },

                // === Settings / account ===
                { "Account Settings", "အကောင့် ဆက်တင်များ" },
                { "Manage your personal details, company profile, and account security", "သင့်ကိုယ်ရေး အချက်အလက်များ၊ ကုမ္ပဏီပရိုဖိုင်နှင့် အကောင့် လုံခြုံရေးကို စီမံပါ" },
                { "Change Password", "စကားဝှက် ပြောင်းရန်" },
                { "Current Password", "လက်ရှိ စကားဝှက်" },
                { "New Password", "စကားဝှက်အသစ်" },
                { "Update Password", "စကားဝှက် ပြင်ဆင်ပါ" },
                { "Phone number cannot be changed", "ဖုန်းနံပါတ်ကို ပြောင်းလဲ၍ မရပါ" },
                { "Email address cannot be changed", "အီးမေးလ်လိပ်စာကို ပြောင်းလဲ၍ မရပါ" },
                { "Update Profile", "ပရိုဖိုင် ပြင်ဆင်ပါ" },
                { "Auto-filled", "အလိုအလျောက် ဖြည့်ပေးသည်" },
                { "Auto-filled:", "အလိုအလျောက် ဖြည့်ပေးသည်:" },
                { "Trust Score", "ယုံကြည်မှု အမှတ်" },
                { "Sustainability Reports", "ရေရှည်တည်တံ့မှု အစီရင်ခံစာများ" },
                { "Track your environmental impact, trust score and waste diversion", "သင့် ပတ်ဝန်းကျင်အပေါ် သက်ရောက်မှု၊ ယုံကြည်မှုအမှတ်နှင့် စွန့်ပစ်ပစ္စည်းလမ်းကြောင်းပြောင်းမှုကို ခြေရာခံပါ" },
                { "Waste Diverted", "လမ်းကြောင်းပြောင်းထားသော စွန့်ပစ်ပစ္စည်း" },
                { "Awaiting producer confirmation.", "ထုတ်လုပ်သူ အတည်ပြုရန် စောင့်ဆိုင်းနေ။" },
                { "matches", "ကိုက်ညီမှုများ" },
                { "matches - pick the right one", "ကိုက်ညီမှုများ - မှန်ကန်သောတစ်ခုကို ရွေးပါ" },
                { "pick the right one", "မှန်ကန်သော တစ်ခုကို ရွေးပါ" },
                { "Found", "တွေ့ရှိသည်" },
                { "for", "အတွက်" },

                // === Pickup / map geocode hints ===
                { "Pickup History", "ယူဆောင်မှု မှတ်တမ်း" },
                { "Completed Pickups", "ပြီးစီးသော ယူဆောင်မှုများ" },
                { "Pickup Location", "ယူဆောင်မည့် တည်နေရာ" },
                { "Pick-up location address", "ယူဆောင်မည့်နေရာ လိပ်စာ" },
                { "Pickup activity is summarized on your dashboard", "ယူဆောင်မှု လှုပ်ရှားမှုများကို သင့်ဒက်ရှ်ဘုတ်တွင် အကျဉ်းချုပ် ဖော်ပြထားသည်" },
                { "Manage your waste pickup requests and monitor your environmental footprint", "သင့် စွန့်ပစ်ပစ္စည်း ယူဆောင်မှု တောင်းဆိုချက်များကို စီမံပြီး ပတ်ဝန်းကျင်အပေါ် သက်ရောက်မှုကို စောင့်ကြည့်ပါ" },
                { "Confirm to Collect", "ယူဆောင်ရန် အတည်ပြုပါ" },
                { "Click", "နှိပ်ပါ" },
                { "Drag or use", "ဆွဲယူပါ သို့မဟုတ် သုံးပါ" },
                { "(or press Enter) to jump there, or click the map to drop your pin", "(သို့မဟုတ် Enter နှိပ်၍) ထိုနေရာသို့ ခုန်ရန်၊ သို့မဟုတ် မြေပုံကို နှိပ်၍ သင့်တည်နေရာအမှတ် ချရန်" },
                { "(or press Enter) to jump there, or click the map to drop your pin. Drag or use", "(သို့မဟုတ် Enter နှိပ်၍) ထိုနေရာသို့ ခုန်ရန်၊ သို့မဟုတ် မြေပုံကို နှိပ်၍ တည်နေရာအမှတ် ချပါ။ ဆွဲယူပါ သို့မဟုတ် သုံးပါ" },
                { "Click a spot on the map above", "အပေါ်ရှိ မြေပုံပေါ်တွင် နေရာတစ်ခု နှိပ်ပါ" },
                { "Click the map to move it", "ရွှေ့ရန် မြေပုံကို နှိပ်ပါ" },
                { "Click the map or drag the pin to adjust.", "ချိန်ညှိရန် မြေပုံကို နှိပ်ပါ သို့မဟုတ် တည်နေရာအမှတ်ကို ဆွဲယူပါ။" },
                { "Type your street, city or region above first", "အပေါ်တွင် သင့်လမ်း၊ မြို့ သို့မဟုတ် တိုင်းဒေသကြီးကို ဦးစွာ ရိုက်ပါ" },
                { "Type your street, city or region above first.", "အပေါ်တွင် သင့်လမ်း၊ မြို့ သို့မဟုတ် တိုင်းဒေသကြီးကို ဦးစွာ ရိုက်ပါ။" },
                { "Type your street, city or region and tap", "သင့်လမ်း၊ မြို့ သို့မဟုတ် တိုင်းဒေသကြီးကို ရိုက်၍ နှိပ်ပါ" },
                { "Typing the address boxes also updates the map automatically", "လိပ်စာ အကွက်များတွင် ရိုက်ခြင်းဖြင့် မြေပုံကိုလည်း အလိုအလျောက် ပြောင်းလဲပေးသည်" },
                { "Typing the address boxes also updates the map automatically.", "လိပ်စာ အကွက်များတွင် ရိုက်ခြင်းဖြင့် မြေပုံကိုလည်း အလိုအလျောက် ပြောင်းလဲပေးသည်။" },
                { "Looking up address...", "လိပ်စာ ရှာဖွေနေသည်..." },
                { "Lookup failed (network)", "ရှာဖွေမှု မအောင်မြင်ပါ (ကွန်ရက်)" },
                { "Lookup failed (network). You can still click directly on the map to set the pin.", "ရှာဖွေမှု မအောင်မြင်ပါ (ကွန်ရက်)။ သို့သော် မြေပုံပေါ်တွင် တိုက်ရိုက် နှိပ်၍ တည်နေရာအမှတ် ချနိုင်သေးသည်။" },
                { "no exact address found for this spot", "ဤနေရာအတွက် အတိအကျ လိပ်စာ မတွေ့ပါ" },
                { "Not pinned yet", "တည်နေရာအမှတ် မချရသေးပါ" },
                { "Not pinned yet. Click a spot on the map above.", "တည်နေရာအမှတ် မချရသေးပါ။ အပေါ်ရှိ မြေပုံပေါ်တွင် နေရာတစ်ခု နှိပ်ပါ။" },
                { "Pinned at", "အမှတ်ချထားသည့်နေရာ" },
                { "You can still click directly on the map to set the pin", "တည်နေရာအမှတ်ချရန် မြေပုံပေါ်တွင် တိုက်ရိုက် နှိပ်နိုင်သေးသည်" },
                { "to fine-tune", "ချိန်ညှိရန်" },
                { "to fine-tune. Address, City and Region auto-fill from the pin.", "ချိန်ညှိရန်။ လိပ်စာ၊ မြို့နှင့် တိုင်းဒေသကြီးများသည် တည်နေရာအမှတ်မှ အလိုအလျောက် ဖြည့်ပေးသည်။" },
                { "to create one", "တစ်ခု ဖန်တီးရန်" },
                { "No match for", "တိုက်ဆိုင်မှု မတွေ့ပါ" },
                { "outside Myanmar", "မြန်မာနိုင်ငံ အပြင်ဘက်" },
                { "Try \"City, Region\" or click the map", "\"မြို့၊ ဒေသ\" ကဲ့သို့ ရိုက်ပါ သို့မဟုတ် မြေပုံကို နှိပ်ပါ" },
                { "Try \"City, Region\" or click the map.", "\"မြို့၊ ဒေသ\" ကဲ့သို့ ရိုက်ပါ သို့မဟုတ် မြေပုံကို နှိပ်ပါ။" },
                { "Searching for", "ရှာဖွေနေသည်" },
                { "Add latitude/longitude in Settings to enable proximity ranking.", "အနီးအဝေး အဆင့်သတ်မှတ်မှုကို ဖွင့်ရန် ဆက်တင်များတွင် လတ္တီတွဒ်/လောင်ဂျီတွဒ် ထည့်ပါ။" },

                // === Recycler dashboard / browse / pay ===
                { "Recycler Dashboard", "ပြန်လည်အသုံးပြုသူ ဒက်ရှ်ဘုတ်" },
                { "Browse Available Waste", "ရရှိနိုင်သော စွန့်ပစ်ပစ္စည်းများကို ရှာဖွေပါ" },
                { "Browse available waste, track your requests, and monitor your recycling impact.", "ရရှိနိုင်သော စွန့်ပစ်ပစ္စည်းများကို ရှာဖွေပြီး သင့်တောင်းဆိုချက်များကို ခြေရာခံကာ သင့် ပြန်လည်အသုံးပြုမှု သက်ရောက်ချက်ကို စောင့်ကြည့်ပါ။" },
                { "Available Waste", "ရရှိနိုင်သော စွန့်ပစ်ပစ္စည်းများ" },
                { "Total Orders", "စုစုပေါင်း အော်ဒါများ" },
                { "In Progress", "လုပ်ဆောင်နေဆဲ" },
                { "Completed Orders", "ပြီးစီးသော အော်ဒါများ" },
                { "Search", "ရှာဖွေပါ" },
                { "Filter", "စစ်ထုတ်ပါ" },
                { "Sort By", "စီရန်" },
                { "Best Match", "အကောင်းဆုံး ကိုက်ညီမှု" },
                { "Lowest Price", "ဈေး အနည်းဆုံး" },
                { "Newest", "အသစ်ဆုံး" },
                { "Any", "မည်သည့်အမျိုးအစားမဆို" },
                { "Title, category, subtype, location", "ခေါင်းစဉ်၊ အမျိုးအစား၊ အမျိုးအခွဲ၊ တည်နေရာ" },
                { "Max Distance (km)", "အများဆုံး အကွာအဝေး (km)" },
                { "No available waste listings match your criteria.", "သင့်သတ်မှတ်ချက်များနှင့် ကိုက်ညီသော စွန့်ပစ်ပစ္စည်းစာရင်းများ မရှိပါ။" },
                { "Recommended matches are ranked by proximity, category, quantity and trust.", "အကြံပြုထားသော ကိုက်ညီမှုများကို အနီးအဝေး၊ အမျိုးအစား၊ ပမာဏနှင့် ယုံကြည်မှုတို့ဖြင့် အဆင့်သတ်မှတ်ထားသည်။" },
                { "Your business profile has no saved location, so distance matching is unavailable.", "သင့်လုပ်ငန်းပရိုဖိုင်တွင် သိမ်းထားသော တည်နေရာ မရှိသောကြောင့် အကွာအဝေးကိုက်ညီမှုကို မသုံးနိုင်ပါ။" },
                { "General", "အထွေထွေ" },
                { "Orders you have placed in the marketplace, with their status.", "ဈေးကွက်တွင် သင့်တင်ထားသော အော်ဒါများနှင့် ၎င်းတို့၏ အခြေအနေများ။" },
                { "You haven't placed any orders yet.", "သင်အော်ဒါများ မတင်ရသေးပါ။" },
                { "You have not placed any orders yet.", "သင်အော်ဒါများ မတင်ရသေးပါ။" },
                { "Your order has been placed successfully!", "သင့်အော်ဒါကို အောင်မြင်စွာ တင်သွင်းပြီးပါပြီ။" },
                { "Recent Orders", "လတ်တလော လုပ်ဆောင်ချက်များ" },
                { "View all orders", "အော်ဒါအားလုံး ကြည့်ရန်" },
                { "Order Summary", "အော်ဒါ အကျဉ်းချုပ်" },
                { "Delivery / Pickup", "ပို့ဆောင်မှု / ယူဆောင်မှု" },
                { "Payment Method", "ငွေပေးချေမှု နည်းလမ်း" },
                { "Delivery Address", "ပို့ဆောင်မည့် လိပ်စာ" },
                { "Total", "စုစုပေါင်း" },
                { "Receipt", "ပြေစာ" },
                { "Awaiting Your Payment", "သင့်ငွေပေးချေမှုကို စောင့်ဆိုင်းနေ" },
                { "Waiting for Seller", "ရောင်းချသူကို စောင့်ဆိုင်းနေ" },
                { "Pay Now", "ယခု ငွေပေးချေပါ" },
                { "Pay when the material is delivered / picked up.", "ပစ္စည်း ပို့ဆောင်ပြီး / ယူဆောင်ပြီးမှ ငွေပေးချေပါ။" },
                { "Cancel order", "အော်ဒါ ပယ်ဖျက်ပါ" },
                { "This closes the order.", "ဤလုပ်ဆောင်မှုကြောင့် အော်ဒါ ပိတ်ပါမည်။" },
                { "Confirm Received", "လက်ခံရရှိကြောင်း အတည်ပြုပါ" },
                { "Confirm you have received this order? This closes it.", "ဤအော်ဒါကို လက်ခံရရှိပြီလား? ၎င်းက အော်ဒါကို ပိတ်ပါမည်။" },
                { "Confirm You Received It", "လက်ခံရရှိကြောင်း အတည်ပြုပါ" },
                { "confirm receipt", "လက်ခံရရှိကြောင်း အတည်ပြုရန်" },
                { "confirmed", "အတည်ပြုပြီး" },
                { "You Can Still Cancel", "သင်သည် ပယ်ဖျက်နိုင်ဆဲဖြစ်သည်" },
                { "Back to My Orders", "ကျွန်ုပ်၏ အော်ဒါများသို့ ပြန်သွားရန်" },
                { "Back to Marketplace", "ဈေးကွက်သို့ ပြန်သွားရန်" },
                { "Back to Dashboard", "ဒက်ရှ်ဘုတ်သို့ ပြန်သွားရန်" },
                { "Back to Listings", "စာရင်းများသို့ ပြန်သွားရန်" },
                { "Make Payment", "ငွေပေးချေရန်" },
                { "Payment submitted.", "ငွေပေးချေမှု တင်သွင်းပြီးပါပြီ။" },
                { "Your payment has been", "သင့်ငွေပေးချေမှုသည်" },
                { "Choose Payment Method", "ငွေပေးချေမှုနည်းလမ်း ရွေးပါ" },
                { "Choose a payment method on the right first, then upload a screenshot / picture of your transfer as payment proof.", "ညာဘက်တွင် ငွေပေးချေမှုနည်းလမ်းကို ဦးစွာရွေးပြီး ငွေလွှဲကြောင်း အထောက်အထားအဖြစ် ငွေလွှဲမှု စခရင်ရှော့ / ပုံ တင်ပါ။" },
                { "Select a payment method to see how to pay.", "မည်သို့ပေးချေရမည်ကို ကြည့်ရန် ငွေပေးချေမှုနည်းလမ်းတစ်ခု ရွေးပါ။" },
                { "Scan this QR with your", "သင့်ဘဏ်အက်ပ်ဖြင့် ဤ QR ကို စကင်ဖတ်ပါ" },
                { "app, then upload a screenshot of your payment as a receipt.", "အက်ပ်ဖြင့် စကင်ဖတ်ပြီး သင့်ငွေပေးချေမှုကို ပြေစာအဖြစ် စခရင်ရှော့ ပို့ပါ။" },
                { "Upload Transaction / Receipt Picture", "ငွေလွှဲ / ပြေစာ ပုံ တင်ပါ" },
                { "Upload a screenshot / picture of your transfer as payment proof.", "ငွေလွှဲကြောင်း အထောက်အထားအဖြစ် စခရင်ရှော့ / ပုံ တင်ပါ။" },
                { "Upload your payment receipt for the producer to confirm.", "ထုတ်လုပ်သူ အတည်ပြုရန် သင့်ငွေပေးချေမှု ပြေစာ တင်ပါ။" },
                { "Payment proof image", "ငွေပေးချေမှု အထောက်အထား ပုံ" },
                { "Payment QR code", "ငွေပေးချေမှု QR ကုဒ်" },
                { "Awaiting seller confirmation", "ရောင်းချသူ အတည်ပြုရန် စောင့်ဆိုင်းနေ" },
                { "Awaiting delivery", "ပို့ဆောင်မှု စောင့်ဆိုင်းနေ" },
                { "Confirm Payment", "ငွေပေးချေမှု အတည်ပြုပါ" },
                { "Payment Confirmed", "ငွေပေးချေမှု အတည်ပြုပြီး" },
                { "Total Amount Paid", "ပေးချေပြီး စုစုပေါင်းပမာဏ" },
                { "Recycling Business Information", "ပြန်လည်အသုံးပြုရေး လုပ်ငန်း အချက်အလက်များ" },
                { "Recycling Business Location", "ပြန်လည်အသုံးပြုရေး လုပ်ငန်း တည်နေရာ" },
                { "by the producer", "ထုတ်လုပ်သူက" },
                { "Item", "အမျိုးအမည်" },
                { "Done", "ပြီးဆုံး" },
                { "Request", "တောင်းဆိုချက်" },
                { "Pay Method", "ငွေပေးချေရန် နည်းလမ်း" },

                // === Admin ===
                { "Admin Control Center", "စီမံခန့်ခွဲမှု ထိန်းချုပ်ရေးစင်တာ" },
                { "Welcome back, Admin", "ကြိုဆိုပါသည်၊ စီမံခန့်ခွဲသူ" },
                { "System Architecture & Operations Management (Myanmar MSME Platform)", "စနစ် ဖွဲ့စည်းပုံနှင့် လုပ်ငန်းဆောင်ရွက်မှု စီမံခန့်ခွဲမှု (မြန်မာ MSME ပလက်ဖောင်း)" },
                { "System Active", "စနစ် အလုပ်လုပ်နေ" },
                { "1. Registered Users", "၁။ မှတ်ပုံတင်ထားသော သုံးစွဲသူများ" },
                { "2. Waste Listings", "၂။ စွန့်ပစ်ပစ္စည်းစာရင်းများ" },
                { "3. Home Waste Producers", "၃။ အိမ်သုံး စွန့်ပစ်ပစ္စည်း ထုတ်လုပ်သူများ" },
                { "4. Orders In Progress", "၄။ လုပ်ဆောင်နေဆဲ အော်ဒါများ" },
                { "1. Recent Registered Users", "၁။ မကြာသေးသော မှတ်ပုံတင်ထားသော သုံးစွဲသူများ" },
                { "Username", "အသုံးပြုသူအမည်" },
                { "Role", "အခန်းကဏ္ဍ" },
                { "No registered users found", "မှတ်ပုံတင်ထားသော သုံးစွဲသူများ မတွေ့ပါ" },
                { "2. Waste Listings Verification", "၂။ စွန့်ပစ်ပစ္စည်းစာရင်းများ စစ်ဆေးခြင်း" },
                { "No listings pending verification", "စစ်ဆေးရန် ဆိုင်းငံ့နေသော စာရင်းများ မရှိပါ" },
                { "Users & Roles Management", "အသုံးပြုသူများနှင့် အခန်းကဏ္ဍများ စီမံခန့်ခွဲမှု" },
                { "Search by Name, Phone, or Email...", "အမည်၊ ဖုန်း သို့မဟုတ် အီးမေးလ်ဖြင့် ရှာဖွေပါ..." },
                { "All Roles (Non-Admin)", "အခန်းကဏ္ဍအားလုံး (စီမံခန့်ခွဲသူမဟုတ်သူများ)" },
                { "Home Waste", "အိမ်သုံး စွန့်ပစ်ပစ္စည်း" },
                { "Company Name", "ကုမ္ပဏီအမည်" },
                { "Registration No", "မှတ်ပုံတင် နံပါတ်" },
                { "Delete User", "သုံးစွဲသူ ဖျက်ရန်" },
                { "Are you sure you want to permanently delete user", "ဤသုံးစွဲသူကို အပြီးတိုင် ဖျက်မည်မှာ သေချာပါသလား" },
                { "User Details", "သုံးစွဲသူ အသေးစိတ်" },
                { "This action cannot be undone", "ဤလုပ်ဆောင်မှုကို ပြန်ဖျက်၍ မရပါ" },
                { "Delete Permanently", "အပြီးတိုင် ဖျက်ပါ" },
                { "Suspend Account", "အကောင့် ရပ်ဆိုင်းရန်" },
                { "Activate Account", "အကောင့် ပြန်လည်အသုံးပြုရန်" },
                { "Suspended", "ရပ်ဆိုင်းထားသည်" },
                { "Suspend this account? The user will not be able to sign in until it is activated again.", "ဤအကောင့်ကို ရပ်ဆိုင်းမည်လား။ ပြန်လည်အသုံးပြုခွင့်ပြုသည်အထိ အသုံးပြုသူ ဝင်ရောက်၍ မရနိုင်ပါ။" },
                { "Activate this account so the user can sign in again?", "အသုံးပြုသူ ပြန်လည်ဝင်ရောက်နိုင်ရန် ဤအကောင့်ကို ပြန်လည်အသုံးပြုခွင့်ပြုမည်လား။" },
                { "Account Status", "အကောင့် အခြေအနေ" },
                { "Active", "အသုံးပြုနေသည်" },
                { "Member Since", "အဖွဲ့ဝင်ဖြစ်သည့်နေ့" },
                { "Admin Settings", "စီမံခန့်ခွဲသူ ဆက်တင်များ" },
                { "Manage system admin security and credentials", "စနစ် စီမံခန့်ခွဲသူ၏ လုံခြုံရေးနှင့် အထောက်အထားများကို စီမံပါ" },
                { "Every marketplace order and where it currently stands", "ဈေးကွက်အော်ဒါတိုင်းနှင့် ၎င်းတို့၏ လက်ရှိအခြေအနေ" },
                { "Total Shown", "ပြသထားသော စုစုပေါင်း" },
                { "Order Status", "အော်ဒါ အခြေအနေ" },
                { "units", "ယူနစ်များ" },
                { "No marketplace orders yet", "ဈေးကွက်အော်ဒါများ မရှိသေးပါ" },
                { "Listing Approvals Management", "စာရင်းတင် အတည်ပြုမှု စီမံခန့်ခွဲမှု" },
                { "No Img", "ပုံမရှိ" },
                { "No listings available", "စာရင်းများ မရရှိနိုင်ပါ" },
                { "Approve", "အတည်ပြုပါ" },
                { "Reason", "အကြောင်းရင်း" },
                { "Reject Listing", "စာရင်း ငြင်းပယ်ရန်" },
                { "Provide a reason why", "အကြောင်းရင်း ဖြည့်ပါ" },
                { "is being rejected", "ငြင်းပယ်ခံနေရသည်" },
                { "The producer will see this message", "ဤစာတိုကို ထုတ်လုပ်သူ မြင်ရပါမည်" },
                { "e.g. Missing required details, invalid quantity, prohibited items...", "ဥပမာ - လိုအပ်သော အချက်အလက်များ မပြည့်စုံခြင်း၊ ပမာဏ မမှန်ကန်ခြင်း၊ တားမြစ်ထားသော ပစ္စည်းများ..." },
                { "Contact Messages", "ဆက်သွယ်ရေး စာတိုများ" },
                { "Customer Inquiries", "ဖောက်သည်များ၏ မေးမြန်းချက်များ" },
                { "Unread", "မဖတ်ရသေး" },
                { "Mark All as Read", "အားလုံးကို ဖတ်ပြီးအဖြစ် မှတ်ပါ" },
                { "Mark as Read", "ဖတ်ပြီး" },
                { "Read", "ဖတ်ပြီး" },
                { "No messages found", "စာတိုများ မတွေ့ပါ" },
                { "User #", "သုံးစွဲသူ နံပါတ်" },
                { "Message", "စာတို" },

                // === Error pages ===
                { "Something went wrong", "တစ်စုံတစ်ရာ မှားယွင်းသွားပါသည်" },
                { "An unexpected error occurred while processing your request", "သင့်တောင်းဆိုချက်ကို လုပ်ဆောင်နေစဉ် မမျှော်လင့်သော အမှားတစ်ခု ဖြစ်ပွားခဲ့သည်" },
                { "Please try again later", "ကျေးဇူးပြု၍ နောက်မှ ထပ်ကြိုးစားပါ" },
                { "Page not found", "စာမျက်နှာ မတွေ့ပါ" },
                { "The page you are looking for does not exist or has been moved", "သင်ရှာဖွေနေသော စာမျက်နှာသည် မရှိပါ သို့မဟုတ် ရွှေ့ပြောင်းထားပါသည်" },

                // === Late additions (verified single-pass coverage) ===
                { "Confirm you have received order", "ဤအော်ဒါကို လက်ခံရရှိကြောင်း အတည်ပြုပါ" },
                { "Match", "ကိုက်ညီမှု" },
                { "Paying…", "ငွေပေးချေနေသည်…" },
                { "Pending Orders", "ဆိုင်းငံ့ထားသော အော်ဒါများ" },
                { "Products", "ထုတ်ကုန်များ" },
                { "The stock will be released back to the listing.", "ပစ္စည်းပမာဏသည် စာရင်းသို့ ပြန်လည်ရောက်ရှိပါမည်။" },
                { "Unit", "ယူနစ်" },
                { "Price Per Unit (MMK)", "တစ်ယူနစ်လျှင် ဈေး (MMK)" },
                { "Description", "ဖော်ပြချက်" },
                { "Save", "သိမ်းဆည်း" },
                { "Saved", "သိမ်းဆည်းပြီး" },
                { "Saved to your saved materials.", "သင့်သိမ်းဆည်းထားသော ပစ္စည်းများထဲသို့ သိမ်းဆည်းပြီးပါပြီ။" },
                { "Removed from your saved materials.", "သင့်သိမ်းဆည်းထားသော ပစ္စည်းများထဲမှ ဖယ်ရှားပြီးပါပြီ။" },
                { "Saved Materials", "သိမ်းဆည်းထားသော ပစ္စည်းများ" },
                { "Listings you bookmarked for later.", "နောက်မှ ပြန်ကြည့်ရန် သိမ်းဆည်းထားသည့် ကြော်ငြာများ။" },
                { "Distance from your business location", "သင့်လုပ်ငန်းတည်နေရာမှ အကွာအဝေး" },
                { "Mobile navigation", "မိုဘိုင်းလမ်းညွှန်" },
                { "Please sign in to save materials.", "ပစ္စည်းများ သိမ်းဆည်းရန် အကောင့်ဝင်ရောက်ပါ။" },
                { "Listing not found or no longer available.", "ကြော်ငြာကို မတွေ့ပါ သို့မဟုတ် မရရှိနိုင်တော့ပါ။" },

                // === Company verification ===
                { "Company Verification", "ကုမ္ပဏီ အတည်ပြုခြင်း" },
                { "Review DICA registration and verification status for producer companies.", "ထုတ်လုပ်သူ ကုမ္ပဏီများ၏ DICA မှတ်ပုံတင်ခြင်းနှင့် အတည်ပြုမှု အခြေအနေကို စစ်ဆေးပါ။" },
                { "Total Companies", "စုစုပေါင်း ကုမ္ပဏီများ" },
                { "Pending Verification", "အတည်ပြုရန် စောင့်ဆိုင်းနေသည်" },
                { "Verified Companies", "အတည်ပြုပြီး ကုမ္ပဏီများ" },
                { "Suspended Companies", "ရပ်ဆိုင်းထားသော ကုမ္ပဏီများ" },
                { "Search company, registration number or contact...", "ကုမ္ပဏီ၊ မှတ်ပုံတင်နံပါတ် သို့မဟုတ် ဆက်သွယ်သူဖြင့် ရှာဖွေပါ..." },
                { "DICA Status", "DICA အခြေအနေ" },
                { "Verification Status", "အတည်ပြုမှု အခြေအနေ" },
                { "All DICA Statuses", "DICA အခြေအနေ အားလုံး" },
                { "All Verification Statuses", "အတည်ပြုမှု အခြေအနေ အားလုံး" },
                { "Apply", "အသုံးပြုမည်" },
                { "Showing", "ပြသနေသည်" },
                { "No companies found", "ကုမ္ပဏီများ မတွေ့ပါ" },
                { "Not Submitted", "မတင်သွင်းရသေး" },
                { "Submitted", "တင်သွင်းပြီး" },
                { "Mismatch", "မကိုက်ညီပါ" },
                { "Approve Company", "ကုမ္ပဏီ အတည်ပြုမည်" },
                { "Reject Company", "ကုမ္ပဏီ ငြင်းပယ်မည်" },
                { "Suspend Company", "ကုမ္ပဏီ ရပ်ဆိုင်းမည်" },
                { "Reopen Verification", "အတည်ပြုခြင်း ပြန်ဖွင့်မည်" },
                { "Back to Company Verification", "ကုမ္ပဏီ အတည်ပြုခြင်းသို့ ပြန်သွား" },
                { "Company Information", "ကုမ္ပဏီ အချက်အလက်" },
                { "View Public Profile", "အများမြင်နိုင်သော ပရိုဖိုင် ကြည့်ရန်" },
                { "Products Listed", "စာရင်းတင်ထားသော ထုတ်ကုန်များ" },
                { "Verification Decision", "အတည်ပြုမှု ဆုံးဖြတ်ချက်" },
                { "DICA Reference", "DICA ရည်ညွှန်း" },
                { "Last Checked", "နောက်ဆုံး စစ်ဆေးချိန်" },
                { "Verified On", "အတည်ပြုသည့်နေ့" },
                { "Verified By", "အတည်ပြုသူ" },
                { "Rejection Reason", "ငြင်းပယ်ရသည့် အကြောင်းရင်း" },
                { "Suspension reason", "ရပ်ဆိုင်းရသည့် အကြောင်းရင်း" },
                { "Suspension reason (optional)", "ရပ်ဆိုင်းရသည့် အကြောင်းရင်း (မဖြစ်မနေ မလို)" },
                { "Verification History", "အတည်ပြုမှု မှတ်တမ်း" },
                { "No verification history yet.", "အတည်ပြုမှု မှတ်တမ်း မရှိသေးပါ။" },
                { "Status Change", "အခြေအနေ ပြောင်းလဲမှု" },
                { "Verify with DICA", "DICA ဖြင့် အတည်ပြုမည်" },
                { "Re-check with DICA", "DICA ဖြင့် ပြန်စစ်မည်" },
                { "Verify the company with DICA before approving.", "မအတည်ပြုမီ ကုမ္ပဏီကို DICA ဖြင့် အတည်ပြုပါ။" },
                { "State why this company could not be verified.", "ဤကုမ္ပဏီကို အဘယ်ကြောင့် အတည်မပြုနိုင်သည်ကို ဖော်ပြပါ။" },
                { "Add a note for the verification history.", "အတည်ပြုမှု မှတ်တမ်းအတွက် မှတ်ချက် ထည့်ပါ။" },
                { "Created", "ဖန်တီးခဲ့သည်" },
                { "DICA Verified", "DICA အတည်ပြုပြီး" },
                { "DICA Mismatch", "DICA မကိုက်ညီပါ" },
                { "DICA Check Failed", "DICA စစ်ဆေးမှု မအောင်မြင်ပါ" },
                { "Reopened", "ပြန်ဖွင့်ခဲ့သည်" },
                { "Verified Company", "အတည်ပြုပြီး ကုမ္ပဏီ" },
                { "Verification Pending", "အတည်ပြုရန် စောင့်ဆိုင်းနေသည်" },
                { "Verification Rejected", "အတည်ပြုမှု ငြင်းပယ်ခံရသည်" },
                { "Verification Suspended", "အတည်ပြုမှု ရပ်ဆိုင်းထားသည်" },
                { "Approve this company?", "ဤကုမ္ပဏီကို အတည်ပြုမည်လား။" },
                { "Suspend this company?", "ဤကုမ္ပဏီကို ရပ်ဆိုင်းမည်လား။" },

                // === Producer payment methods / QR codes ===
                { "Payment Settings", "ငွေပေးချေမှု ဆက်တင်များ" },
                { "Payment Methods", "ငွေပေးချေမှု နည်းလမ်းများ" },
                { "Choose the payment methods you accept and upload your own QR code for each one. Buyers only see the methods you enable.", "သင်လက်ခံသော ငွေပေးချေမှုနည်းလမ်းများကို ရွေးချယ်ပြီး တစ်ခုစီအတွက် သင့်ကိုယ်ပိုင် QR ကုဒ် တင်ပါ။ ဝယ်ယူသူများသည် သင်ဖွင့်ထားသော နည်းလမ်းများကိုသာ မြင်ရပါမည်။" },
                { "Buyers will only see the payment methods you enable.", "ဝယ်ယူသူများသည် သင်ဖွင့်ထားသော ငွေပေးချေမှုနည်းလမ်းများကိုသာ မြင်ရပါမည်။" },
                { "Enabled methods", "ဖွင့်ထားသော နည်းလမ်းများ" },
                { "Enabled", "ဖွင့်ထားသည်" },
                { "Disabled", "ပိတ်ထားသည်" },
                { "Enable this payment method", "ဤငွေပေးချေမှုနည်းလမ်းကို ဖွင့်ပါ" },
                { "Account Name", "အကောင့် အမည်" },
                { "Account Number", "အကောင့် နံပါတ်" },
                { "QR Code", "QR ကုဒ်" },
                { "Remove current QR code", "လက်ရှိ QR ကုဒ်ကို ဖယ်ရှားပါ" },
                { "Save Payment Settings", "ငွေပေးချေမှု ဆက်တင်များ သိမ်းဆည်းပါ" },
                { "Pay to", "ငွေပေးချေရမည့်သူ" },
                { "Select a payment method to see the QR code and account details.", "QR ကုဒ်နှင့် အကောင့် အသေးစိတ်ကို ကြည့်ရန် ငွေပေးချေမှုနည်းလမ်းတစ်ခုကို ရွေးပါ။" },
                { "No QR code uploaded yet", "QR ကုဒ် မတင်ရသေးပါ" },
                { "Payment setup required", "ငွေပေးချေမှု သတ်မှတ်ရန် လိုအပ်ပါသည်" },
                { "Add Product is locked until you enable at least one payment method and add its account details or QR code.", "ငွေပေးချေမှုနည်းလမ်း အနည်းဆုံးတစ်ခုကို ဖွင့်ပြီး အကောင့်အသေးစိတ် သို့မဟုတ် QR ကုဒ် ထည့်သွင်းသည်အထိ ထုတ်ကုန်ထည့်ခြင်းကို ပိတ်ထားပါသည်။" },
                { "Set Up Payment Methods", "ငွေပေးချေမှု နည်းလမ်းများ သတ်မှတ်ပါ" }
            };

        // ------------------------------------------------------------
        // Popup / alert messages (success + error banners).
        // These are kept separate from the page dictionary so every
        // stored message can be translated into the selected language.
        // ------------------------------------------------------------
        private static readonly Dictionary<string, string> _popupMy =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Password reset is not available. Please contact the administrator for help signing in.", "စကားဝှက် ပြန်လည်သတ်မှတ်ခြင်း မရနိုင်ပါ။ အကောင့်ဝင်ရန် အကူအညီအတွက် စီမံခန့်ခွဲသူကို ဆက်သွယ်ပါ။" },
                { "This email address is already used by another account.", "ဤအီးမေးလ်လိပ်စာကို အခြားအကောင့်တစ်ခုက အသုံးပြုနေပြီးဖြစ်ပါသည်။" },
                { "Profile updated successfully!", "ပရိုဖိုင်ကို အောင်မြင်စွာ ပြင်ဆင်ပြီးပါပြီ။" },
                { "Please fill in all password fields.", "စကားဝှက် အကွက်အားလုံးကို ဖြည့်ပါ။" },
                { "Password updated successfully!", "စကားဝှက်ကို အောင်မြင်စွာ ပြင်ဆင်ပြီးပါပြီ။" },
                { "Current password is incorrect.", "လက်ရှိ စကားဝှက် မှားနေပါသည်။" },
                { "That message no longer exists.", "ထိုစာတိုသည် မရှိတော့ပါ။" },
                { "Please type a reply before sending.", "မပို့မီ ပြန်ကြားချက် ရိုက်ထည့်ပါ။" },
                { "User deleted successfully.", "အသုံးပြုသူကို အောင်မြင်စွာ ဖျက်ပြီးပါပြီ။" },
                { "Cannot delete user due to existing order/exchange history. Suspend the account instead.", "ရှိပြီးသော အော်ဒါ/လဲလှယ်မှု မှတ်တမ်းများကြောင့် အသုံးပြုသူကို ဖျက်၍ မရပါ။ အကောင့်ကို ရပ်ဆိုင်းထားပါ။" },
                { "Requested quantity must be at least 1.", "တောင်းဆိုသော ပမာဏသည် အနည်းဆုံး ၁ ဖြစ်ရမည်။" },
                { "Requested quantity exceeds available stock.", "တောင်းဆိုသော ပမာဏသည် လက်ရှိ ပစ္စည်းပမာဏထက် ကျော်လွန်နေသည်။" },
                { "We could not save your order. Please try again.", "သင့်အော်ဒါကို သိမ်းဆည်း၍ မရပါ။ ထပ်ကြိုးစားပါ။" },
                { "Listing created successfully!", "စာရင်းကို အောင်မြင်စွာ ဖန်တီးပြီးပါပြီ။" },
                { "We could not find that person.", "ထိုသူကို ရှာမတွေ့ပါ။" },
                { "This is your own listing. Messages are for conversations with buyers or sellers.", "ဤသည်မှာ သင့်ကိုယ်ပိုင် စာရင်းဖြစ်သည်။ စာတိုများသည် ဝယ်ယူသူ သို့မဟုတ် ရောင်းချသူများနှင့် စကားပြောရန် ဖြစ်သည်။" },
                { "Type a message before sending.", "မပို့မီ စာတို ရိုက်ထည့်ပါ။" },
                { "Order not found.", "အော်ဒါကို မတွေ့ပါ။" },
                { "You can only pay after the producer accepts your order.", "ထုတ်လုပ်သူက သင့်အော်ဒါကို လက်ခံပြီးမှသာ ငွေပေးချေနိုင်ပါသည်။" },
                { "Please choose a payment method.", "ငွေပေးချေမှုနည်းလမ်းကို ရွေးပါ။" },
                { "Please attach a payment receipt / transfer screenshot.", "ငွေပေးချေမှု ပြေစာ / ငွေလွှဲ စခရင်ရှော့ကို ပူးတွဲပါ။" },
                { "Receipt image must be smaller than 5 MB.", "ပြေစာပုံသည် 5 MB ထက် သေးရမည်။" },
                { "Only real image files (JPG, PNG, GIF, WEBP, BMP) up to 5 MB are accepted.", "5 MB အထိ စစ်မှန်သော ပုံဖိုင်များ (JPG, PNG, GIF, WEBP, BMP) ကိုသာ လက်ခံသည်။" },
                { "Payment recorded. The producer will confirm after reviewing your receipt.", "ငွေပေးချေမှုကို မှတ်တမ်းတင်ပြီးပါပြီ။ ထုတ်လုပ်သူသည် သင့်ပြေစာကို စစ်ဆေးပြီးနောက် အတည်ပြုပါမည်။" },
                { "This order can no longer be cancelled. Only orders the producer has not accepted yet can be cancelled.", "ဤအော်ဒါကို ပယ်ဖျက်၍ မရတော့ပါ။ ထုတ်လုပ်သူ မလက်ခံရသေးသော အော်ဒါများကိုသာ ပယ်ဖျက်နိုင်သည်။" },
                { "Order cancelled. The reserved stock has been returned to the listing.", "အော်ဒါကို ပယ်ဖျက်ပြီးပါပြီ။ သိမ်းဆည်းထားသော ပစ္စည်းပမာဏကို စာရင်းသို့ ပြန်လည်ထည့်သွင်းပြီးပါပြီ။" },
                { "Receipt confirmed. This order is now complete.", "ပြေစာကို အတည်ပြုပြီးပါပြီ။ ဤအော်ဒါသည် ယခု ပြီးစီးပါပြီ။" },
                { "Payment has not been confirmed yet, so this order cannot be closed.", "ငွေပေးချေမှုကို မအတည်ပြုရသေးသောကြောင့် ဤအော်ဒါကို ပိတ်၍ မရပါ။" },
                { "Nothing to confirm yet. This order is still waiting on the seller.", "အတည်ပြုရန် မရှိသေးပါ။ ဤအော်ဒါသည် ရောင်းချသူကို စောင့်ဆိုင်းနေဆဲဖြစ်သည်။" },
                { "This order is already closed and cannot be disputed.", "ဤအော်ဒါသည် ပိတ်ပြီးဖြစ်၍ အငြင်းပွားမှု ပြုလုပ်၍ မရပါ။" },
                { "Please describe the problem so the producer and admin can help.", "ထုတ်လုပ်သူနှင့် စီမံခန့်ခွဲသူ ကူညီနိုင်ရန် ပြဿနာကို ဖော်ပြပါ။" },
                { "Your dispute was recorded. The producer and an administrator have been notified.", "သင့်အငြင်းပွားမှုကို မှတ်တမ်းတင်ပြီးပါပြီ။ ထုတ်လုပ်သူနှင့် စီမံခန့်ခွဲသူကို အကြောင်းကြားပြီးပါပြီ။" },
                { "Quantity must be at least 1.", "ပမာဏသည် အနည်းဆုံး ၁ ဖြစ်ရမည်။" },
                { "Your recycling request has been submitted!", "သင့်ပြန်လည်အသုံးပြုရေး တောင်းဆိုချက်ကို အောင်မြင်စွာ တင်သွင်းပြီးပါပြီ။" },
                { "Payment secured in escrow. The producer can now release the waste.", "ငွေပေးချေမှုကို အာမခံ (escrow) တွင် လုံခြုံစွာ သိမ်းဆည်းထားပါသည်။ ထုတ်လုပ်သူသည် ယခု စွန့်ပစ်ပစ္စည်းကို ထုတ်ပေးနိုင်ပါပြီ။" },
                { "Only image files (JPG, PNG, GIF, WEBP, BMP) up to 5 MB are accepted.", "5 MB အထိ ပုံဖိုင်များ (JPG, PNG, GIF, WEBP, BMP) ကိုသာ လက်ခံသည်။" },
                { "Receipt confirmed. Transaction completed and escrow released!", "ပြေစာကို အတည်ပြုပြီးပါပြီ။ အရောင်းအဝယ် ပြီးစီးပြီး အာမခံငွေ ထုတ်ပေးပြီးပါပြီ။" },
                { "Thank you for your rating!", "သင့်အဆင့်သတ်မှတ်ချက်အတွက် ကျေးဇူးတင်ပါသည်။" },
                { "Business profile updated successfully!", "လုပ်ငန်းပရိုဖိုင်ကို အောင်မြင်စွာ ပြင်ဆင်ပြီးပါပြီ။" },
                { "Pickup request created successfully!", "ယူဆောင်မှု တောင်းဆိုချက်ကို အောင်မြင်စွာ ဖန်တီးပြီးပါပြီ။" },
                { "Stock cannot be negative.", "ပစ္စည်းပမာဏသည် အနုတ်ဖြစ်၍ မရပါ။" },
                { "Order accepted.", "အော်ဒါကို လက်ခံပြီးပါပြီ။" },
                { "Marked as delivered. Waiting for the buyer to confirm they received it.", "ပို့ဆောင်ပြီးအဖြစ် မှတ်သားပြီးပါပြီ။ ဝယ်ယူသူ လက်ခံရရှိကြောင်း အတည်ပြုရန် စောင့်ဆိုင်းနေသည်။" },
                { "Confirm the payment first. You can only mark delivery once you have the money.", "ငွေပေးချေမှုကို ဦးစွာ အတည်ပြုပါ။ ငွေရရှိပြီးမှသာ ပို့ဆောင်ပြီးအဖြစ် မှတ်သားနိုင်သည်။" },
                { "Order rejected. Stock has been returned to the listing.", "အော်ဒါကို ငြင်းပယ်ပြီးပါပြီ။ ပစ္စည်းပမာဏကို စာရင်းသို့ ပြန်လည်ထည့်သွင်းပြီးပါပြီ။" },
                { "Money received. When you have delivered the waste, mark the order as completed.", "ငွေရရှိပါပြီ။ စွန့်ပစ်ပစ္စည်းကို ပို့ဆောင်ပြီးသောအခါ အော်ဒါကို ပြီးစီးအဖြစ် မှတ်သားပါ။" },
                { "Listing updated successfully!", "စာရင်းကို အောင်မြင်စွာ ပြင်ဆင်ပြီးပါပြီ။" },
                { "Listing updated and sent to the admin for approval.", "စာရင်းကို ပြင်ဆင်ပြီး အတည်ပြုရန် စီမံခန့်ခွဲသူထံ ပို့ပြီးပါပြီ။" },
                { "Listing deleted successfully.", "စာရင်းကို အောင်မြင်စွာ ဖျက်ပြီးပါပြီ။" },
                { "Settings updated successfully!", "ဆက်တင်များကို အောင်မြင်စွာ ပြင်ဆင်ပြီးပါပြီ။" },
                { "Order marked refunded and both parties notified.", "အော်ဒါကို ငွေပြန်အမ်းပြီးအဖြစ် မှတ်သားပြီး နှစ်ဖက်စလုံးကို အကြောင်းကြားပြီးပါပြီ။" },
                { "Dispute resolved and both parties notified.", "အငြင်းပွားမှုကို ဖြေရှင်းပြီး နှစ်ဖက်စလုံးကို အကြောင်းကြားပြီးပါပြီ။" },
                { "Please log in to send a message.", "စာတိုပို့ရန် အကောင့်ဝင်ရောက်ပါ။" },
                { "Invalid data submitted.", "တင်သွင်းသော အချက်အလက် မမှန်ကန်ပါ။" },
                { "Message sent successfully!", "စာတို အောင်မြင်စွာ ပို့ပြီးပါပြီ။" },

                // === Company verification ===
                { "Company verified successfully.", "ကုမ္ပဏီကို အောင်မြင်စွာ အတည်ပြုပြီးပါပြီ။" },
                { "Company rejected.", "ကုမ္ပဏီကို ငြင်းပယ်ပြီးပါပြီ။" },
                { "Company suspended.", "ကုမ္ပဏီကို ရပ်ဆိုင်းပြီးပါပြီ။" },
                { "Company moved back to pending review.", "ကုမ္ပဏီကို အတည်ပြုရန် စောင့်ဆိုင်းစစ်ဆေးမှုသို့ ပြန်ရွှေ့ပြီးပါပြီ။" },
                { "DICA record verified successfully.", "DICA မှတ်တမ်းကို အောင်မြင်စွာ အတည်ပြုပြီးပါပြီ။" },
                { "This company has no registration number to check with DICA.", "ဤကုမ္ပဏီတွင် DICA ဖြင့် စစ်ဆေးရန် မှတ်ပုံတင်နံပါတ် မရှိပါ။" },
                { "The registration number could not be found in the DICA registry.", "မှတ်ပုံတင်နံပါတ်ကို DICA မှတ်တမ်းတွင် မတွေ့ပါ။" },
                { "Please provide a reason for rejecting the company.", "ကုမ္ပဏီကို ငြင်းပယ်ရသည့် အကြောင်းရင်း ဖြည့်ပါ။" },

                // === Producer payment methods / QR codes ===
                { "Payment settings saved.", "ငွေပေးချေမှု ဆက်တင်များကို သိမ်းဆည်းပြီးပါပြီ။" },
                { "{0} needs a QR code before it can be enabled.", "{0} ကို ဖွင့်ရန် QR ကုဒ် လိုအပ်ပါသည်။" },
                { "This producer has not set up any payment methods yet.", "ဤထုတ်လုပ်သူသည် ငွေပေးချေမှုနည်းလမ်းများကို မသတ်မှတ်ရသေးပါ။" },
                { "Please choose one of the payment methods offered by this producer.", "ဤထုတ်လုပ်သူ ပေးထားသော ငွေပေးချေမှုနည်းလမ်းများထဲမှ တစ်ခုကို ရွေးပါ။" },
                { "Please set up and enable at least one payment method with your account details or QR code before adding new products.", "ထုတ်ကုန်အသစ်များ မထည့်မီ အကောင့်အသေးစိတ် သို့မဟုတ် QR ကုဒ်ဖြင့် ငွေပေးချေမှုနည်းလမ်း အနည်းဆုံးတစ်ခုကို သတ်မှတ်ပြီး ဖွင့်ပါ။" },
                { "Payment setup saved. You can now add products.", "ငွေပေးချေမှု သတ်မှတ်မှု သိမ်းဆည်းပြီးပါပြီ။ ယခု ထုတ်ကုန်များ ထည့်နိုင်ပါပြီ။" }
            };

        /// <summary>Translate (alias kept short for less churn in views).</summary>
        public static string T(string en)
        {
            return L(en);
        }
    }
}