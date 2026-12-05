# Changelog

Comprehensive changelog of **Skymu** since base commit
**`86b618010eb9e4ff97e82dd8bdc0f5f705705bc1`** (2026-11-14, "urdu lang fixes"),
covering every commit up to **`70698586`** (2026-12-05, master).

**Scope:** 262 commits (incl. merges) · ~1307 files changed · ~59,400 insertions / ~88,100 deletions.
Source: `git log 86b618010eb9e4ff97e82dd8bdc0f5f705705bc1..HEAD` (commit subjects + diffs).

---

## Headline

**Full port from WPF/Windows-only to cross-platform Avalonia**, with a `Yggdrasil`
abstraction layer and pluggable `*.smp` providers (Discord, Matrix, Tox, Stub, Chat
Completions), native OS theming, an unread system, persistence in SkymuDB, native
CAPTCHA, native sound, and cross-platform packaging/CI. Legacy WPF/WinForms, the
**Bifrost** networking library, "Skymu Legacy", and several legacy code paths were
removed; **.NET minimum lowered to .NET 5**; **macOS minimum lowered to 10.13**.

---

## 1. Framework / platform migration (WPF → Avalonia 11.3.23)

- Added Avalonia + `Classic.Avalonia.Theme`; `AvaloniaHelpers`; conventional `Program.cs`.
- Ported `MainWindowBase`, `LoginWindowBase`, `SkinnedWindow`, `SliceControl`, `QuickLTB`,
  `SharedServices`, `Dialog`, `ErrorWindow`, `SkypeAeroFrame`, `NativeTheme(GTK/Win32/MacOS)`.
- Ported `<Page>`s → `<UserControl>`s; `Pack URI`s → `avares`; `PresentationFramework` →
  Avalonia themes; `System.Windows.Input/Documents/Visibility/ResizeMode/WindowStyle`
  → Avalonia equivalents; `IsVisible` bools; `ActualWidth/Height`, `ActualThemeVariant`;
  converters → `IValueConverter`; mouse events → `Pointer*`; **`SliceControl` into
  `Skymu.Controls`**; consolidated menu bar (`NativeMenuBar`).
- `ViewModels` (`MainViewModel`, `LoginViewModel`) ported; `ImageHelper`, `Colorizer`,
  `CredentialManager`, `LanguageManager`, `Formatter`, `SoundManager`, `Dialog`, etc.
- Formatted all XAML; consolidated native `MenuBar`; `Avalonia.Effect` replacing
  legacy WPF/DirectX shader logic.
- Removed: **all WinForms**, **WPF Fluent port files**, **Bifrost networking**,
  **Skymu Legacy**, **HWND interop**, Windows-only functionality, legacy assets/unused
  folders, `Skymu_Updates` options page (merged into `Skymu_StartupBehavior`), `Loading
  user data` bootstrap (now lazy-load avatars), `Message` virtualization for now,
  `IsDownloaded` state in file downloads, `NotImplementedCommand`-only items where wired.
- **`.NET`:** minimum **.NET 8 → .NET 5**; `net5.0`, `RollForward=LatestMajor`,
  crossplatform runtime; `Publish` config; native compilation CI rework.
- **macOS minimum 10.15 Catalina → 10.13 High Sierra**; macOS/Linux app icons;
  `GTK3` experimental; native menu bar on macOS/Linux; `netstandard2.0` `Yggdrasil`.
- Windows `GDI` text rendering + GDI kerning/advance patch; `DirectWrite` patch;
  `Skia` cache size bump.

## 2. Application structure

- `Universal` (`App`) static; `Universal.Plugin`, `PluginList`, `ActiveViewModel`,
  `SkymuHttpClient`, `Lang`, `CurrentUser`, `Theme`, `NotImplemented`, `OpenURL`, …
- `Skymu.Forms` / `Skymu.Forms.Pages` / `Skymu.Forms.Options`; `Skymu.Controls`;
  `Skymu.UIComponents`; `Skymu.Converters`; `Skymu.Themes.*`; `Skymu.Classes`;
  `Skymu.Helpers`; `Skymu.UserControls`; `Skymu.Crossplatform`.
- `Skymu.Forms.SkinnedWindow` (`ContactSearch`, etc. `IconType`, `sZAPBUTTON_*` buttons);
  `Universal.ShowMessage`, `Universal.ExceptionHandler`, `PresentSkinnedWindow`.
- `DatabaseManager` (**SkymuDB** `Microsoft.Data.Sqlite`): conversations, messages,
  transfers/attachments, avatars, per-conversation ids, hydration, persistence.
- `Package`, `Versioning`, `Migrator`, `SettingsManager`, `LanguageManager`, `Colorizer`,
  `EmojiDictionary`, `HeadHelper`, `CredentialManager`/`SecretProtection`, `Tray`,
  `AutoLaunch`, `PlatformInformation`, `AvatarHydrator`, `UnreadCoordinator`.
- **Plugin system** `PluginManager.LoadFrom`, `ICore`, `IExtras`, `ICaptcha`, `ICall`,
  `Yggdrasil` `ClickableConfiguration(s)`, `ClickableItemType`, `Attachment[]`,
  `ConversationType`, `PresenceStatus`, `ConversationItem`, `Message`, `User`, `Group`,
  `DirectMessage`, `Server`/`ServerChannel`/`ServerMember`/`Role`, `Bottles`, etc.
- Plugins included: **Discord**, **Matrix**, **Tox**, **Stub**, **Chat Completions**.

## 3. Messaging

- `Message`: `Attachment[]` (**multiple attachments**), `IsForwarded`, `RoleColor`,
  `ParentMessage`, `Identifier`, `PreviousMessage*`, …
- **Multiple images in one message**: previously one embedded `<Image>`; now a code-built
  **`Skymu.Controls.MessageImages : WrapPanel`** constructs one `Image` per image
  attachment (`Image`/`ThumbnailImage`, bytes, `MaxWidth/Height`, `Stretch`, `OpenImage`).
- **DB persistence** of all attachments (`Transfers`, `WriteAttachments`/`ReadAttachments`,
  `attachmentIndex`, `isImage`, `fullsize_url`, `filename`, `filesize`, `bytestransferred`,
  `chatmsg_index`, `status`, `@type`, `flags`, `is_permanent`, `chatmsg_type`,
  `@pk_id`, `@convo_id`, `@dialog_partner`, `@body_xml`, `@parent_id`, `@remote_id`, …).
- **Discord multi-attachment**: `MessageParser.ParseAttachments` adds **all** images +
  files, `ParseStickers` (PNG/APNG/GIF stickers), `media = stickers + attachments`.
- **Discord stickers** render as image attachments; APNG regardless of format type.
- **Inline GIFs**, **AnimatedGifCache**, `InlineGifUrlResolver`, `AvatarHydrator`.
- **Clipboard attachment paste + upload progress UI**, **receiving files**,
  **persistent URL-only file attachments**, **downloaded file state/path**,
  **cross-platform file extension icons**, **`FileAttachmentControl`**.
- **`FileAttachmentControl`** localization; **`sSTARTCHAT_*`**…; message menu fixes;
  **`MessageMenu`** (`sCHAT_*`, `sF_CHAT_*`, `sBUDDYMENU_*`, `sCONVERSATION_*` localized).
- `ParentMessage` reply rendering; `ReplyBodyConverter`; `AuthorDisplayNameConverter`;
  `MsgIDMultiToVisibilityConverter`; `IsCurrentUserToVisibilityConverter`.
- `Formatter`, `FormatFullTextConverter`, `FormatFullActionMessageConverter`, Markdig,
  `Clickable` rendering, hyperlinks, **server role colors**, **`Author.Me`/`Other`/`Unread`**.
- **Reply to message**; **`CancelReply`**; **`ReplyTarget`**; `Cancel reply` X; `Escape`;
  `sCHAT_*` reply header; **"Replying to X"** (was `Replying to X - "Y"`);
  `@mention` integration with reply.
- **EDIT MESSAGE (new):** `EditMessageCommand`, `MainViewModel.EditMessage`, `EditTarget`,
  `Universal.Plugin.EditMessage`, current-user-only, fills composer with message body,
  sends edit; no reply panel/X/header; **composer slice index 2**; message body `Highlighter`.
- **@MENTION MENU (new):** `@` in `MessageTextBox` in `Group`/`DirectMessage`; compact
  **`Skymu.Controls.MentionMenu`** `Popup` above caret, moving with caret, left-aligned,
  `TopEdgeAlignedLeft`, hide on window deactivate / restore on activate; matches
  `DisplayName` **or** `Username`, shows display name, ordered most→least, **top auto-
  selected**, **`TAB`** completes, **`ENTER`** selects+sends first, **click** selects,
  **↑/↓** navigate, **`ESC`** closes, **space after `@` gives up**; **Tahoma 11**, no
  rounded corners, **`Card.Background`/`Card.Border`/`Text.VeryHighContrast` + `Background`
  selected**, `IsLightDismissEnabled=false`, `Focusable=false`; `MentionHelper`;
  **on send resolves `User.Identifier`, emits `ClickableConfiguration` `ClickableItemType.User`**
  (`DelimiterLeft` + id + `DelimiterRight`, e.g. Discord `<@id>`, `<@!id>`, Matrix `@… `).
- `@`-mention `<@id>` etc; `Clickable` configs; `ReplaceIDWithName`.

## 4. Message rendering / formatting

- `Formatter`, `Markdig`, `Run`, `Hyperlink`, **`ShowServerNicknames`** (opt-in nicknames),
  role colors, action messages, `CallStartedNotice`/`CallEndedNotice`, **`ParentMessage`**,
  `ReplyBodyConverter`, `StringFormat`, `MultiBinding`, **`Run`**, `TextTrimming`, `Replying`.
- `ConversationItem` types; `DateHeaderItem`; **date & category headers**; **date headers
  preserved**; **recycled list rows stay clickable**; grouped conversation list;
  **`NoInsetListBox`**; virtualization removed; `FindIndex`, `ConversationList`.
- `CompactConversationTypeConverter`, **`SliceControl`**, `NullDependent*Converter`s,
  `BoolInverter`, `EnumToBoolean`, `AssetLoader`, `MsgByteArrayToImageConverter`,
  `RetrieveImageAttachment`, `BoolToWhiteForeground`, `MsgIDMultiToVisibility`, …

## 5. Conversation list / sidebar / unread

- **Unread counts across plugins & themes**; `UnreadCoordinator`; sidebar unread tabs;
  Discord server unreads; **server unread client-side disabled**; unread accuracy fixes;
  unread tracking after closing conversations; incoming messages + opening conversation;
  `sCONV_MARK_UNREAD`, `sCONVERSATION_MARK_UNREAD`, `sCONVERSATION_MARK_READ`.
- **Recents last-message previews + unread counts**; **live sidebar search filtering**;
  preserve date headers; **tab clicks keep open conversation**; **Skype 7 grouped list hook**;
  recents; **`sCONVERSATION_*`**; server order from Discord guild folders; server-channel
  selection; **`sCONTACT_QF_HINT`**; `ClearTreeSelection`; `SearchBox`.
- **`GlobalUserCount`** on bottom → opens **user list window**; `UserCountUpdated`;
  `sMENU_*`…; **`Universal.SKYMU_WEBSITE_USERS`**.
- `ConversationMenu` (`ConversationMenu` `sBUDDYMENU_*`, `sMAINMENU_*`, `sCONV_*`,
  `sSHARE_MENU_*`, `sCONVERSATION_MENU_*`, localized); **`ViewProfileCommand`**;
  `ContextMenuConversation`; right-click **doesn't visually select**; `NotImplementedCommand`.
- `Message` `Attachments`; `sCHAT_MENU_*`; `sF_CHAT_*`; `MessageMenu`.

## 6. Userlist / Profile / Mention additions (this range, recent)

- **`Skymu.Forms.Pages.Userlist`** (`Conversation`-independent `sBUDDYMENU_VIEWPROFILE`-style
  `SkinnedWindow`, **`ContactSearch`**, `sZAPBUTTON_CLOSE`, `ButtonLeft` **"Refresh data"**,
  **`Universal.SkymuHttpClient`**, `Universal.SKYMU_WEBSITE_USERS`, `Settings.DisableSWS`,
  **`loading user details`**, `ScrollViewer`, every API field, `online_count`/`timestamp`,
  `last_ping` **HH:MM:SS AM/PM**, `plugin on Skymu version codename`, 2-line entry, `Refresh`);
  **`view list of online users`** in **Skype** menu; `sBUDDYMENU_VIEWPROFILE`…; `MainViewModel.ViewProfileCommand`.
- **`Skymu.Forms.Profile`** reworked: **`Profile(Conversation)`**, `sF_USERPROFILE_*`,
  `sF_USERENTRY_LABEL_USERNAME`, `sZAPBUTTON_CLOSE`, DM vs `Group` rows, members,
  `post-it`…; profile card assets; `Avatar.Shadow`.
- **`ContextMenus`** localized; `IsCurrentUserToVisibilityConverter`.
- **`Highlighter` (renamed from `post-it-note-yellow`)**: `LinearGradientBrush`, per-colorway,
  `IsEditingMessageConverter`, `Matches(ReplyTarget|EditTarget)`, `post-it`/body highlight.
- **Skype splitter grippers**: movable **`SkypeSplitter`** + **`ChatTopBarSplitter`**;
  centered `StackPanel`; **3 × 2×2 `Text.VeryHighContrast` 50% opacity squares, 2px spacing**;
  ChatTopBar trio hidden on **Home**, shown on **Chat**; (`Cursor`, `Grid`, `Panel` wrapper).

## 7. Theming / colorways / Skype themes

- Themes **Skype4 / Skype5 / Skype6 / Skype7**; Skype **Home** native recreation;
  **Skype Aero** frame; `Skype7` fixes; `Skype4` crash fix; **native Skype** theming.
- `Colorways`: `default`, `discord`, `newdiscord`, `pink`, `purple`, `red`, `uwpdark`;
  **no restart for colorway**; `DynamicResource`; `Card.*`, `Text.*`, `Metro.*`,
  `Strip.*`, `Accent`, `Avatar.*`, `Unread.*`, `Message.*`, `Home.*`, `WindowFrame.*`,
  `Background`, `Separator`, `Chatbar`, `Sidebar`, `Settings`, `EmojiFlyout`, …;
  `Colorizer`, `NativeTheme`, **`Metro.*`**, light/dark, `Metro.IsDarkTheme`, `NikoIcons`.
- **`Highlighter`** per-colorway gradient.
- **`Skymu` Funky Mode**; `Colorway.*`; Skype Home theming; `sMAINMENU_*`; native menu bar.

## 8. `Yggdrasil`

- **`Yggdrasil` `netstandard2.0`**; `ICore`, `Message`, `Conversation`, `User`, `Participant`,
  `Metadata`, `Role`, `Server*`, `Attachment`, `AttachmentType`, `ClickableConfiguration`,
  `ClickableItemType`, `ConversationType`, `PresenceStatus`, `Bottles`, `AuthTypeInfo`,
  `ExtraConfiguration`, `Message` extensions, `ConversationItem`, `CallStarted/EndedNotice`,
  `ActionMessage`, `Role.GetHighestColor`, `Message.ParentMessage`, `IsForwarded`, `RoleColor`.
- Refactors; `ClickableConfiguration` tests; `Bottles`; enumerations; `Unread*`; `Versioning`.

## 9. Providers / plugins

- **Discord**: attachments/stickers multi, APNG, **server roles/colors**, `ShowServerNicknames`,
  **contact lookup**, **friend requests**, **CAPTCHA** (`hCaptcha`, **browser fallback**,
  `ICaptcha`, `CaptchaSolver`, `hCaptcha` resize, `friend` **friends warning**,
  **`CAPTCHA login`**, `DiscordToken`, `UserStore`, `GuildRoleStore`, `MessageParser`,
  `DownloadImageBytes`/`DownloadBytes`, `WebSocket`, `Discord` `ClickableConfigurations`
  (`<@!`,`<@`,`<@&`,`<#`,`>`), `SendMessage`, `EditMessage`, guild folders, `UNREAD`…,
  **password login temp-disabled**, `Conversation`/`Server`, `DialogTube`/`MessageTube`,
  `InternalHttpClient`, `SkymuDB` image cache migration, avatar hash, `message_snapshots`,
  `referenced_message`, `mentions`, `global_name`, `Anonymous`, `ReplaceIDWithName`…
- **Matrix**: `ClickableConfiguration` `@`/` `, `#`/` `; plugin.
- **Tox**: `ClickableConfigurations` empty; Tox avatar guard; encrypted saves; `PresenceStatus`.
- **Stub**: plugin; `ClickableConfigurations`; `OnlineCount`.
- **Chat Completions**: plugin; no `ClickableConfigurations`.
- **CAPTCHA** universal `hCaptcha`; `CaptchaSolver`.
- **`Package`, plugin packaging `.smp`, `Package.cs`, `SkymuPackage`, `PluginPopup`, `PluginManager`.**

## 10. Networking / services / security

- **Removed `Bifrost`** networking; `Bifrost-TLS` (where kept) CA-chain enforcement fixes
  (then removed); **`Universal.SkymuHttpClient`** shared; `UserServerAPI`, `SkymuSession`,
  **`SKYMU_WEBSERVICES_USERSERVER`**, `SKYMU_WEBSITE*`, `SKYMU_WEBSERVICES_PACKAGE_REPO`,
  `GITHUB_*`, `DISCORD_SERVER_INVITE`, `SKYMU_WEBSITE_PRIVACY`, `SKYMU_WEBSITE_USERS`…;
  **`Skymu Web Services` opt-in/out** + `Settings.DisableSWS`; **speed test** + cancel;
  **`UserCount`**; `Universal.OpenURL`; `HttpClient`, `ResponseHeadersRead`, stream drain,
  `ArrayPool`, `DownloadBytes`, `DownloadImageBytes`, `Universal.SkymuHttpClient`…
- **Credentials**: `CredentialManager` → cross-platform + **`Devlooped.CredentialManager`**;
  `SecretProtection` (DPAPI→crossplatform); purge stale credential files; encrypted Tox;
  `CredentialManager`. **`Universal.CurrentUser`**; `SkymuSession`.
- **NativeAOT/CI groundwork**: `Publish`, `Microsoft.DotNet.ILCompiler`, `NativeAOT`,
  native compilation rework, `RuntimeIdentifiers`, `PublishAot`-prep, `SelfContained`,
  `RollForward`, `SuppressTfmSupportBuildWarnings`, `net5.0`, `netstandard2.0`, `app.manifest`.
- **`System.Text.Json`**, `JsonNode`, `JsonSerializer`, `System.Text.RegularExpressions`, `Markdig`.
- **`Microsoft.Data.Sqlite`**, `SQLite`, `SQLitePCLRaw`.
- **Sound**: `SoundManager` crossplatform + **native sound library**; `Silk.NET.OpenAL(.Soft.Native)`;
  `NAudio`; skymu sounds; `IM_SENT`, file transfer sounds.
- **QRCoder**; `hCaptcha`; `System.Management`/`Microsoft.Win32.Registry` (Windows-gated).

## 11. `Skymu` UI controls / forms / options

- `SliceControl`, `MainMenuBar`, `ContextMenus`, `MessageImages`, `MentionMenu`,
  `FileAttachmentControl`, `InlineGifControl`, `QuickLTB`, `LoginMenuBar`, `SkinnedWindow`,
  `SkinnedWindow.IconType`, `PresentSkinnedWindow`, `Options`, `SkinnedWindow`.
- `Options` pages rework; `Skymu_StartupBehavior`; `Skymu_Updates` removal; `Funky Mode`;
  `Themes`, `Colorways`, `LookAndFeel`, `Notifications`, `PrivacyServices`, `Account`,
  `CallsSounds`, `Advanced/Debug`, `General`, `Dialog`, `Updater`, `AddContact`,
  `AccountManager`, `ErrorWindow`, `About`, `Home`, `Notification`, `IncomingCall`, `CallScreen`.
- `AccountManager` + bug fixes + `ContactRequest`; `AddContact` + `sZAPBUTTON_CLOSE`; `CAPTCHA`.
- `Updater` + GitHub releases + `Package`; versioning; `sZAPBUTTON_*`; `About`; `Copyright`.
- `Preferences`/`SettingsManager`; `Settings.Default`; `BrandingName`; `NikoIcons`; `Anonymize`;
  `ShowServerNicknames`; `DisableSWS`; `Language`; `ShowHiddenConversation`; `Notification`…
- `Unread` `sCONV_MARK_UNREAD`; `sSTATUSMENU_*`; `sMAINMENU_*`; `sF_*`; `sBUDDYMENU_*`;
  `sZAPBUTTON_*`; `sCHAT_*`; `sCONVERSATION_*`; `sGROUP_*`; `sSUBDIALOG_*`; `sSTATUS*`.

## 12. Localization

- `LanguageManager`, `Universal.Lang`, `*.lang`, `s_LANGUAGE_NAME`, `Format`, `Skype→BrandingName`;
  huge key sets; **`sZAPBUTTON_CLOSE`, `sBUDDYMENU_VIEWPROFILE`, `sCHAT_EDIT_MESSAGE`,
  `sF_USERPROFILE_*`, `sF_USERENTRY_LABEL_USERNAME`, `sBUDDYMENU_*`, `sMAINMENU_*`,
  `sCONVERSATION_*`, `sCONV_*`, `sSHARE_MENU_*`, `sSTATUSMENU_*`, `sF_USERPROFILE_CAPTION2`, …**;
  new **`sCONVERSATION_MENU_CHANGE_TOPIC`**; removed **hardcoded** strings → `{Binding [key], Source={StaticResource Lang}}`;
  **urdu lang fixes** (base); `French`, `Danish`, `etc.`; `s_LANGUAGE_NAME`; macOS/Linux
  language dir fix; `Settings.BrandingName` replacement; `skype:`→`skymu:`.
- **`French`, `english`, `english-skype-7.39`, `skymu-pirate-english`, `skymu-genz-english`, …**.

## 13. Unread, notifications, status

- `UnreadCoordinator`, `UnreadCount`, `sCONV_MARK_UNREAD`, `Notification`, `IncomingCall`,
  `PresenceStatus`, `SetStatusCommand`, `sSTATUSMENU_*`, `sTRAYHINT_*`, `sTRAYMENU_*`,
  `Notification.Setting`, ping notification honoring, clear on sign out, `ActiveViewModel`.
- **Calls**: `CallScreen`, `CallStartedNotice`, `CallEndedNotice`, **`mute` sync with call
  audio (`issue #44`)**, `ICall`, `PresenceStatus`, `sMAINMENU_CALL_*`, `sZAPBUTTON_*`,
  `sCALL_*`, `sCONVERSATION_MARK_*`, `HideLeftHandSide`, `FillMessagePanelHost`, etc.;
  Skype 7 calls fix; Tox avatar guard (`issue #112`); `IncomingCall`; `CALL_TOOLBAR_*`.

## 14. Performance / memory

- `Audit and bound RAM, cache, task lifetimes`; `AnimatedGifCache` bound; `ArrayPool`;
  `ConditionalWeakTable`; shared `HttpClient`; `ResponseHeadersRead`; `Skia` cache;
  **remove message virtualization for now**; `Kill virtualization`; lazy-load avatars;
  bootstrap-before-show; fix memleak/perf; `_isDownloading`; `MaxPendingPreviews`;
  `SoundManager`, `_pendingPreviewMessages`; `Dispatcher`, `GC`, `WeakReference`, `Timer`…

## 15. Build / CI / packaging / distribution

- `run-tests.bat`; **`Skytest`** unit tests (`XUnit`, `312`); `GdiAdvancePatchTests`, etc.
- **CI** `.github` `ci-build.yml` + `workflows` rework multi-platform (win/linux/mac, arm, arm64,
  x64); `Publish`; `NSIS`; **installer**; `WiX`; release installer names; `gh actions`;
  `nightly`; `Skymu Nightly` icon; `PublishReadyToRun`, `TieredPGO`, `NoWarn`, `Warnings`;
  `RollForward=LatestMajor`, `SelfContained`, `net5.0`, `netstandard2.0`, `osx-*`/`linux-*`;
  `Remove patches`, `gitignore`, `License`, `README`, `NSIS`, `Tools`, `NSIS`, `.github`.
- `Skymu.sln`; `Skymu.csproj`; `Yggdrasil.csproj`; `Skytest.csproj`; `app.config`;
  `app.manifest`; `Properties/AssemblyInfo`; `LangVersion=latest`; `AllowUnsafeBlocks`.
- `LICENSE.md`, `README.md`, `NSIS`, `Tools`, `Skytest`, `Plugins`, `Images`, `.gitignore`.

## 16. Removals (notable)

WPF, WinForms, `PresentationFramework`, `Skymu Legacy`, `Skymu_Updates`, `Loading user data`,
`IsDownloaded`, message virtualization, **Bifrost**, `Bifrost-TLS`, `Skype7` re-add,
`Delete Skype7`+restore, `HWND`, `Aero` attempts removed, `native toolbar`,
`rowicons`, legacy assets, `Shaders`, `Patches`, `unused assets`, `WPF/DirectX shaders`,
`System.Windows.*`, `Skype Home webpage`, `COM`, `NativeAOT`/Windows-only paths removed,
`Pack URIs`, `WinForms`, `Skype Credit`, etc.

## 17. Fixed issues (referenced)

`#28` (nicknames), `#44` (mute sync), `#54` (ping notifs), `#89` (Tox null cred),
`#112` (Tox avatar), `#121`, `#124`, `#125`, `#126`, `#127`, `#128`, `#130`, `#131`,
`#4`, Skype4 crash, `nilfinx`, `bifrost`, `SliceControl`, unread, `Spinner`, GDI,
server-channel selection, localization Linux, `AccountManager`, `CAPTCHA`, `Updater`, …

---

### Complete commit list (chronological)

See `git log 86b618010eb9e4ff97e82dd8bdc0f5f705705bc1..HEAD`. Recent highlights in this range:

`70698586` rename post-it-note-yellow → Highlighter + gradient + per-colorway ·
`7cffe26a` reply/edit yellow body + "Replying to X" · `10ed9edd` Editing message support ·
`ac3fb97e` @mention menu · `4961ef90` profile card · `32bf76ea`/`73bd8c24`/`e31c8627`
user-list window · `06ce13b3` click user count → user list · `2a07e1d0` skype splitter
grippers · `9ca4bc1e` reply header · `af04fae6` Avalonia effects · `3ddf9095` per-colorway
Skype Home · `7b7b7b4d` unread across plugins/themes · `8ecb7e9b` live sidebar search ·
`486fc613` Discord image cache → SkymuDB + `Yggdrasil` refactors · `919f9085` server role
colors · `5bcf0214` unit tests · `e1398623` native theme MacOS/GTK3 · `af139675` inline GIFs ·
`13e05519` RAM/cache audit · `ce887843` no Loading user data · `b073c453` native sound ·
`6bb36711` receiving files · `d2afa088` Discord CAPTCHA · `5b5586a8` Discord friends ·
`4835b5f1` Discord CAPTCHA login · `3fe9b60f`/`035e1704` Discord stickers ·
`25f50ec7` clipboard paste + upload · `50eefd8a` persistent URL-only attachments ·
`ba15a066` persist downloaded · `c253f981` remove patches · `0287a22a` .NET 8→5 ·
`ce9eca9f` macOS 10.13 · plus the full `WPF→Avalonia` port (`4208835e`…`1cd26be1`),
cross-platform `1a781ce7`, `0ca75a6d`, `c1a44bce`, `a5237206`, native theme `fe7804dc`,
Skype Home `00cc157d`, CI `9a02751f`/`389fbcef`, `SliceControl` `d9d25f5e`, etc.
