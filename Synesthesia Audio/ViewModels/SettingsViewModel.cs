using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Maui.Storage;
using Microsoft.Extensions.Logging;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Services;
using Synesthesia_Audio.Services.Logging;

namespace Synesthesia_Audio.ViewModels;

public partial class SettingsViewModel : BaseViewModel
{
    private readonly SettingsService _settingsService;
    private readonly LibraryCacheService _cacheService;
    private readonly MainViewModel _mainViewModel;
    private readonly LogService _logService;
    private readonly ILogger<SettingsViewModel> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IDialogService _dialog;
    private readonly INavigationService _navigation;

    private readonly Synesthesia_Audio.Services.Cloud.ICloudProvider _cloudProvider;
    private readonly ITranslationService _translationService;
    private readonly Services.Translation.NameRomanizationService _nameRomanization;
    private readonly DiscreetModeService _discreetMode;

    private bool _suppressInstantSave = true;
    private bool _updatingR18Lock;

    [ObservableProperty]
    private string _baseAudioFolderPath = string.Empty;

    [ObservableProperty]
    private bool _isDarkMode;

    [ObservableProperty]
    private bool _translateDlsiteTags;

    [ObservableProperty]
    private string _storageType = Synesthesia_Audio.Core.StorageTypes.Local;

    [ObservableProperty]
    private string _cloudServerUrl = string.Empty;

    [ObservableProperty]
    private string _cloudUsername = string.Empty;

    [ObservableProperty]
    private string _cloudPassword = string.Empty;

    [ObservableProperty]
    private bool _isWebDavSelected;

    [ObservableProperty]
    private bool _isLocalSelected = true;

    [ObservableProperty]
    private string _logSummary = string.Empty;

    [ObservableProperty]
    private bool _isBatteryExempt;

    [ObservableProperty]
    private string _translationProvider = TranslationProviders.GTranslate;

    [ObservableProperty]
    private string _translationCustomBaseUrl = string.Empty;

    [ObservableProperty]
    private string _translationCustomAuthHeader = "Authorization";

    [ObservableProperty]
    private string _translationCustomAuthScheme = "Bearer";

    [ObservableProperty]
    private string _translationApiKey = string.Empty;

    [ObservableProperty]
    private string _translationStatus = string.Empty;

    [ObservableProperty]
    private bool _isTestingTranslation;

    public const string AuthMethodNative = "System biometrics (Windows Hello / Device)";
    public const string AuthMethodPin = "App PIN";

    public string[] DiscreetScopeOptions { get; } = { "R-18 works only", "All works" };
    public string[] AuthMethodOptions { get; } = { AuthMethodNative, AuthMethodPin };

    [ObservableProperty]
    private bool _isDiscreetModeEnabled;

    [ObservableProperty]
    private string _discreetScopeDisplay = "R-18 works only";

    [ObservableProperty]
    private bool _maskNsfwCoversInApp = true;

    [ObservableProperty]
    private bool _isR18LockEnabled;

    [ObservableProperty]
    private string _authMethodDisplay = AuthMethodNative;

    [ObservableProperty]
    private string _privacyStatusText = string.Empty;

    public bool CanLockR18Now => _discreetMode.IsR18Unlocked;

    public bool IsScanningLibrary => _mainViewModel.IsScanning;

    public bool CanResetRjCache => !_mainViewModel.IsScanning;

    public string[] TranslationProviderOptions => TranslationProviders.All;

    // GTranslate needs no key, so the key fields only appear for paid providers.
    public bool IsTranslationKeyVisible => TranslationProvider != TranslationProviders.GTranslate;

    public bool IsCustomTranslationSelected => TranslationProvider == TranslationProviders.Custom;

    // Tells the user when the platform couldn't persist a secret, instead of losing it silently.
    public string SecureStorageWarning => _settingsService.SecureStoreWarning ?? string.Empty;

    public bool IsSecureStorageWarningVisible => !string.IsNullOrEmpty(_settingsService.SecureStoreWarning);

    public string BatteryStatusText => IsBatteryExempt ? "Stably Unrestricted" : "Optimized (May stop)";
    public Color BatteryStatusColor => IsBatteryExempt
        ? (IsDarkMode ? Styles.AppColors.SuccessDark : Styles.AppColors.SuccessLight)
        : (IsDarkMode ? Styles.AppColors.WarningDark : Styles.AppColors.WarningLight);

#if ANDROID
    public bool IsBatteryCardVisible => true;
#else
    public bool IsBatteryCardVisible => false;
#endif

    public string AppVersionText => $"Version {AppInfo.Current.VersionString}";

    public SettingsViewModel(SettingsService settingsService, LibraryCacheService cacheService, MainViewModel mainViewModel, Synesthesia_Audio.Services.Cloud.ICloudProvider cloudProvider, LogService logService, ITranslationService translationService, Services.Translation.NameRomanizationService nameRomanization, DiscreetModeService discreetMode, IDialogService dialogService, INavigationService navigationService, ILoggerFactory loggerFactory)
    {
        Title = "Settings";
        _settingsService = settingsService;
        _cacheService = cacheService;
        _mainViewModel = mainViewModel;
        _cloudProvider = cloudProvider;
        _logService = logService;
        _translationService = translationService;
        _nameRomanization = nameRomanization;
        _discreetMode = discreetMode;
        _dialog = dialogService;
        _navigation = navigationService;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<SettingsViewModel>();
        BaseAudioFolderPath = _settingsService.CurrentSettings.BaseAudioFolderPath;
        _cachedLocalPath = !string.IsNullOrEmpty(_settingsService.CurrentSettings.LocalAudioFolderPath)
            ? _settingsService.CurrentSettings.LocalAudioFolderPath
            : (Synesthesia_Audio.Core.StorageTypes.IsLocal(_settingsService.CurrentSettings.StorageType) ? BaseAudioFolderPath : string.Empty);
        _cachedCloudPath = !string.IsNullOrEmpty(_settingsService.CurrentSettings.CloudAudioFolderPath)
            ? _settingsService.CurrentSettings.CloudAudioFolderPath
            : (Synesthesia_Audio.Core.StorageTypes.IsWebDav(_settingsService.CurrentSettings.StorageType) ? BaseAudioFolderPath : string.Empty);
        IsDarkMode = _settingsService.CurrentSettings.IsDarkMode;
        TranslateDlsiteTags = _settingsService.CurrentSettings.TranslateDlsiteTags;
        StorageType = _settingsService.CurrentSettings.StorageType;
        CloudServerUrl = _settingsService.CurrentSettings.CloudServerUrl;
        CloudUsername = _settingsService.CurrentSettings.CloudUsername;
        CloudPassword = _settingsService.CurrentSettings.CloudPassword;
        TranslationProvider = _settingsService.CurrentSettings.TranslationProvider;
        TranslationCustomBaseUrl = _settingsService.CurrentSettings.TranslationCustomBaseUrl;
        TranslationCustomAuthHeader = _settingsService.CurrentSettings.TranslationCustomAuthHeader;
        TranslationCustomAuthScheme = _settingsService.CurrentSettings.TranslationCustomAuthScheme;
        TranslationApiKey = _settingsService.CurrentSettings.TranslationApiKey;

        SyncDiscreetProperties();
        _discreetMode.PropertyChanged += (_, e) =>
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (e.PropertyName is nameof(DiscreetModeService.IsDiscreetModeEnabled)
                    or nameof(DiscreetModeService.DiscreetModeScope)
                    or nameof(DiscreetModeService.MaskNsfwCoversInApp)
                    or nameof(DiscreetModeService.IsR18LockEnabled)
                    or nameof(DiscreetModeService.PreferNativeBiometricLock))
                {
                    SyncDiscreetProperties();
                }
                if (e.PropertyName == nameof(DiscreetModeService.IsR18Unlocked))
                    OnPropertyChanged(nameof(CanLockR18Now));
            });
        };

        _mainViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.IsScanning))
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    OnPropertyChanged(nameof(IsScanningLibrary));
                    OnPropertyChanged(nameof(CanResetRjCache));
                });
            }
        };

        UpdateSelectionStates();
        _suppressInstantSave = false;

        RefreshLogSummaryAsync();
        CheckBatteryStatus();
        _ = RefreshPrivacyStatusAsync();
        _ = LoadSettingsAndSecretsAsync();

        _logger.LogInformation("SettingsViewModel initialized — storage: {Storage}, darkMode: {DarkMode}, translateTags: {TranslateTags}, translation: {Provider}",
            StorageType, IsDarkMode, TranslateDlsiteTags, TranslationProvider);
    }

    private void RefreshLogSummaryAsync()
    {
        _ = Task.Run(() =>
        {
            var summary = _logService.GetLogSummary();
            MainThread.BeginInvokeOnMainThread(() => LogSummary = summary);
        });
    }

    private async Task LoadSettingsAndSecretsAsync()
    {
        try
        {
            await _settingsService.Loaded.ConfigureAwait(false);
            await _settingsService.EnsurePasswordLoadedAsync().ConfigureAwait(false);
            await _settingsService.EnsureApiKeyLoadedAsync().ConfigureAwait(false);

            var current = _settingsService.GetSettingsSnapshot();
            MainThread.BeginInvokeOnMainThread(() =>
            {
                _suppressInstantSave = true;
                try
                {
                    if (string.IsNullOrEmpty(BaseAudioFolderPath)) BaseAudioFolderPath = current.BaseAudioFolderPath;
                    if (string.IsNullOrEmpty(CloudServerUrl)) CloudServerUrl = current.CloudServerUrl;
                    if (string.IsNullOrEmpty(CloudUsername)) CloudUsername = current.CloudUsername;
                    if (string.IsNullOrEmpty(CloudPassword)) CloudPassword = current.CloudPassword;
                    if (string.IsNullOrEmpty(TranslationApiKey)) TranslationApiKey = current.TranslationApiKey;
                    if (string.IsNullOrEmpty(TranslationCustomBaseUrl)) TranslationCustomBaseUrl = current.TranslationCustomBaseUrl;
                    if (string.IsNullOrEmpty(TranslationCustomAuthHeader)) TranslationCustomAuthHeader = current.TranslationCustomAuthHeader;
                    if (string.IsNullOrEmpty(TranslationCustomAuthScheme)) TranslationCustomAuthScheme = current.TranslationCustomAuthScheme;
                    SyncDiscreetProperties();
                    UpdateSelectionStates();
                    OnPropertyChanged(nameof(SecureStorageWarning));
                    OnPropertyChanged(nameof(IsSecureStorageWarningVisible));
                }
                finally
                {
                    _suppressInstantSave = false;
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to finish loading settings/secrets into form");
        }
    }

    public void RefreshStatus()
    {
        RefreshLogSummaryAsync();
        SyncDiscreetProperties();
        _ = RefreshPrivacyStatusAsync();
        OnPropertyChanged(nameof(CanLockR18Now));
        CheckBatteryStatus();
        // Sync folder path if MainViewModel picked one directly.
        var savedPath = _settingsService.CurrentSettings.BaseAudioFolderPath;
        if (!string.IsNullOrEmpty(savedPath) && string.IsNullOrEmpty(BaseAudioFolderPath))
            BaseAudioFolderPath = savedPath;
        OnPropertyChanged(nameof(SecureStorageWarning));
        OnPropertyChanged(nameof(IsSecureStorageWarningVisible));
        _logger.LogDebug("Settings status refreshed — logs: {LogSummary}, batteryExempt: {BatteryExempt}", LogSummary, IsBatteryExempt);
    }

    partial void OnTranslationProviderChanged(string value)
    {
        OnPropertyChanged(nameof(IsTranslationKeyVisible));
        OnPropertyChanged(nameof(IsCustomTranslationSelected));

        if (_suppressInstantSave) return;

        _settingsService.UpdateSettings(s => s.TranslationProvider = value);
        _logger.LogInformation("Translation provider changed to {Provider}", value);
    }

    /// <summary>
    /// The EDRDG licence requires menu-reachable attribution that shows how fresh the name data is.
    /// </summary>
    [RelayCommand]
    private async Task OpenAboutAsync()
    {
        try
        {
            var created = await _nameRomanization.GetBundledDataCreatedAsync();
            await _navigation.PushModalAsync(new Views.AboutSourcesPage(AppInfo.Current.VersionString, created, _loggerFactory.CreateLogger<Views.AboutSourcesPage>()));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not open the About & Sources screen");
        }
    }

    /// <summary>
    /// Tests the typed (unsaved) config by passing it explicitly, so shared settings never hold an unsaved state.
    /// </summary>
    [RelayCommand]
    private async Task SaveTranslationSettingsAsync()
    {
        if (!await ValidateTranslationEndpointAsync()) return;

        _settingsService.UpdateSettings(s =>
        {
            s.TranslationProvider = TranslationProvider;
            s.TranslationApiKey = TranslationApiKey;
            s.TranslationCustomBaseUrl = TranslationCustomBaseUrl;
            s.TranslationCustomAuthHeader = TranslationCustomAuthHeader;
            s.TranslationCustomAuthScheme = TranslationCustomAuthScheme;
        });

        TranslationStatus = "Translation settings saved.";
        _logger.LogInformation("Translation settings saved — provider: {Provider}", TranslationProvider);
    }

    private async Task<bool> ValidateTranslationEndpointAsync()
    {
        if (!string.Equals(TranslationProvider, TranslationProviders.Custom, StringComparison.OrdinalIgnoreCase))
            return true;

        var url = TranslationCustomBaseUrl?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(url))
        {
            await _dialog.AlertAsync("Missing Endpoint URL", "Enter a Base URL for the Custom translation provider.", "OK");
            return false;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out _))
        {
            await _dialog.AlertAsync("Invalid URL", "The Custom translation Base URL is not a valid absolute URL.", "OK");
            return false;
        }

        if (!Synesthesia_Audio.Core.EndpointUrl.IsSecureOrLocal(url))
        {
            await _dialog.AlertAsync("HTTPS Required",
                "Custom translation endpoints must use https:// (plain http:// is only allowed for localhost) so your API key is never sent in cleartext.", "OK");
            return false;
        }

        return true;
    }

    [RelayCommand]
    private async Task TestTranslationAsync()
    {
        if (!await ValidateTranslationEndpointAsync()) return;

        if (!string.Equals(TranslationProvider, TranslationProviders.GTranslate, StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrWhiteSpace(TranslationApiKey))
        {
            TranslationStatus = "Enter an API key before testing.";
            return;
        }

        var probeConfig = new TranslationConfig(
            TranslationProvider, TranslationApiKey, TranslationCustomBaseUrl,
            TranslationCustomAuthHeader, TranslationCustomAuthScheme);

        TranslationStatus = "Testing…";
        IsTestingTranslation = true;
        try
        {
            _translationService.ClearError();
            var translated = await _translationService.TranslateJaToEnAsync("催眠音声", probeConfig);

            if (_translationService.RateLimitRemaining is { } wait)
                TranslationStatus = $"Rate limited — try again in {(int)Math.Ceiling(wait.TotalSeconds)} seconds.";
            else if (!string.IsNullOrWhiteSpace(translated))
                TranslationStatus = $"OK via {TranslationProvider}: {translated}";
            else
                TranslationStatus = _translationService.LastError ?? "No translation returned.";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Translation test failed");
            TranslationStatus = $"Failed: {ex.Message}";
        }
        finally
        {
            IsTestingTranslation = false;
        }
    }

    private void UpdateSelectionStates()
    {
        IsLocalSelected = Synesthesia_Audio.Core.StorageTypes.IsLocal(StorageType);
        IsWebDavSelected = Synesthesia_Audio.Core.StorageTypes.IsWebDav(StorageType);
    }

    private string _cachedLocalPath = string.Empty;
    private string _cachedCloudPath = string.Empty;

    partial void OnStorageTypeChanged(string value)
    {
        var previousIsWebDav = IsWebDavSelected;
        UpdateSelectionStates();

        if (!_suppressInstantSave)
        {
            // Keep Local and WebDAV paths separate so switching modes does not leak Windows paths into WebDAV.
            if (previousIsWebDav && !IsWebDavSelected)
            {
                _cachedCloudPath = BaseAudioFolderPath;
                BaseAudioFolderPath = _cachedLocalPath;
            }
            else if (!previousIsWebDav && IsWebDavSelected)
            {
                _cachedLocalPath = BaseAudioFolderPath;
                BaseAudioFolderPath = _cachedCloudPath;
            }

            _logger.LogInformation("Storage type selection changed to {StorageType}", value);
        }
    }

    partial void OnIsDarkModeChanged(bool value)
    {
        if (_suppressInstantSave) return;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (Application.Current != null)
                Application.Current.UserAppTheme = value ? AppTheme.Dark : AppTheme.Light;
        });

        OnPropertyChanged(nameof(BatteryStatusColor));
        _settingsService.UpdateSettings(s => s.IsDarkMode = value);
        _logger.LogInformation("App theme changed to {Theme}", value ? "Dark" : "Light");
    }

    partial void OnTranslateDlsiteTagsChanged(bool value)
    {
        if (_suppressInstantSave) return;

        _settingsService.UpdateSettings(s => s.TranslateDlsiteTags = value);
        _logger.LogInformation("Translate DLsite tags setting changed to {Value}", value);
    }

    partial void OnIsBatteryExemptChanged(bool value)
    {
        OnPropertyChanged(nameof(BatteryStatusText));
        OnPropertyChanged(nameof(BatteryStatusColor));
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        _logger.LogInformation("Saving library settings — storage: {Storage}, basePath: {BasePath}, serverUrl: {ServerUrl}",
            StorageType, LogRedactor.FileName(BaseAudioFolderPath), LogRedactor.Url(CloudServerUrl));

        if (!await ConfirmInsecureCloudUrlAsync()) return;
        if (!await ValidateTranslationEndpointAsync()) return;

        var previous = _settingsService.GetSettingsSnapshot();
        var sourceChanged = !string.Equals(previous.StorageType, StorageType, StringComparison.OrdinalIgnoreCase) ||
                            !string.Equals(previous.BaseAudioFolderPath, BaseAudioFolderPath, StringComparison.OrdinalIgnoreCase) ||
                            !string.Equals(previous.CloudServerUrl, CloudServerUrl, StringComparison.OrdinalIgnoreCase);

        if (IsWebDavSelected) _cachedCloudPath = BaseAudioFolderPath;
        else _cachedLocalPath = BaseAudioFolderPath;

        // One atomic update so no reader sees settings half old, half new.
        _settingsService.UpdateSettings(s =>
        {
            s.BaseAudioFolderPath = BaseAudioFolderPath;
            s.LocalAudioFolderPath = _cachedLocalPath;
            s.CloudAudioFolderPath = _cachedCloudPath;
            s.IsDarkMode = IsDarkMode;
            s.TranslateDlsiteTags = TranslateDlsiteTags;
            s.StorageType = StorageType;
            s.CloudServerUrl = CloudServerUrl;
            s.CloudUsername = CloudUsername;
            s.CloudPassword = CloudPassword;
            s.TranslationProvider = TranslationProvider;
            s.TranslationCustomBaseUrl = TranslationCustomBaseUrl;
            s.TranslationCustomAuthHeader = TranslationCustomAuthHeader;
            s.TranslationCustomAuthScheme = TranslationCustomAuthScheme;
            s.TranslationApiKey = TranslationApiKey;
        });

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (Application.Current != null)
            {
                Application.Current.UserAppTheme = IsDarkMode ? AppTheme.Dark : AppTheme.Light;
            }
        });

        try
        {
            if (sourceChanged || _cacheService.GetAllWorks().Count == 0)
            {
                await _mainViewModel.ScanLibraryCommand.ExecuteAsync(null);
                _logger.LogInformation("Library settings saved and library scan started");
            }
            else
            {
                await _mainViewModel.InitializeAsync();
                _logger.LogInformation("Library settings saved and library refreshed");
                await _dialog.AlertAsync("Saved", "Settings saved.", "OK");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Saving settings succeeded but the library rescan failed");
            await _dialog.AlertAsync("Saved, but the rescan failed",
                "Your settings were saved. Rescanning the library failed:\n\n" + ex.Message, "OK");
        }
    }

    /// <summary>
    /// Over http:// the WebDAV credentials go out as clear-text Basic auth, so the user must explicitly accept that.
    /// </summary>
    private async Task<bool> ConfirmInsecureCloudUrlAsync()
    {
        if (!Synesthesia_Audio.Core.StorageTypes.IsWebDav(StorageType)) return true;
        if (string.IsNullOrWhiteSpace(CloudServerUrl)) return true;
        if (CloudServerUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return true;

        if (!CloudServerUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            return true; // Unknown scheme; the connection test will report it.
        }

        _logger.LogWarning("WebDAV server URL is not using HTTPS — asking the user to confirm");

        var confirmed = await _dialog.ConfirmAsync(
            "Unencrypted connection",
            "This WebDAV address uses http://, not https://.\n\n" +
            "Your username and password are sent as Basic authentication with no encryption, so anyone on " +
            "the network path can read them. They can also copy or modify the files you stream.\n\n" +
            "Android also blocks plain http to non-local addresses, so this will only work on desktop.\n\n" +
            "Use an https:// address instead, or continue to accept the risk.",
            "Use it anyway",
            "Cancel");

        if (!confirmed)
        {
            _logger.LogInformation("User declined to save an unencrypted WebDAV URL");
        }

        return confirmed;
    }

    [RelayCommand]
    private async Task BrowseCloudFolderAsync()
    {
        if (!await ConfirmInsecureCloudUrlAsync()) return;
        _logger.LogInformation("Browsing cloud folders — server: {ServerUrl}", LogRedactor.Url(CloudServerUrl));

        // The picker gets its own connection from the form, so it never browses with the saved (possibly stale) credentials.
        var connection = new Services.Cloud.WebDavConnection(CloudServerUrl, CloudUsername, CloudPassword);

        try
        {
            var result = await _cloudProvider.TestConnectionAsync(connection);
            if (!result.Success)
            {
                _logger.LogWarning("Cloud folder browse aborted — connection test failed: {Error}", result.ErrorMessage);
                await _dialog.AlertAsync("Connection Failed", $"Could not browse folders because the cloud connection test failed:\n\n{result.ErrorMessage}", "OK");
                return;
            }

            var modal = new Views.CloudFolderPickerPage(_cloudProvider, connection, BaseAudioFolderPath, (selectedPath) =>
            {
                BaseAudioFolderPath = selectedPath;
                _logger.LogInformation("Cloud folder selected: {Path}", LogRedactor.FileName(selectedPath));
            }, _loggerFactory.CreateLogger<Views.CloudFolderPickerPage>());

            await _navigation.PushModalAsync(new NavigationPage(modal));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to browse cloud folders");
            await _dialog.AlertAsync("Browse Error", $"Failed to browse cloud folders: {ex.Message}", "OK");
        }
    }

    [RelayCommand]
    private async Task TestCloudConnectionAsync()
    {
        if (!await ConfirmInsecureCloudUrlAsync()) return;
        _logger.LogInformation("Testing WebDAV connection — server: {ServerUrl}", LogRedactor.Url(CloudServerUrl));

        var connection = new Services.Cloud.WebDavConnection(CloudServerUrl, CloudUsername, CloudPassword);

        try
        {
            var result = await _cloudProvider.TestConnectionAsync(connection);
            if (result.Success)
            {
                _logger.LogInformation("WebDAV connection test succeeded — server: {ServerUrl}", LogRedactor.Url(CloudServerUrl));
                await _dialog.AlertAsync("Connection Success", "Successfully connected to WebDAV server!", "OK");
            }
            else
            {
                _logger.LogWarning("WebDAV connection test failed — server: {ServerUrl}, error: {Error}", LogRedactor.Url(CloudServerUrl), result.ErrorMessage);
                await _dialog.AlertAsync("Connection Failed", $"Could not connect to WebDAV server.\n\nDetails:\n{result.ErrorMessage}", "OK");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WebDAV connection test error — server: {ServerUrl}", LogRedactor.Url(CloudServerUrl));
            await _dialog.AlertAsync("Connection Error", $"An error occurred: {ex.Message}", "OK");
        }
    }

    [RelayCommand]
    private async Task PickFolderAsync()
    {
#if ANDROID
        var permission = await Permissions.CheckStatusAsync<AudioStoragePermission>();
        if (permission != PermissionStatus.Granted)
        {
            permission = await Permissions.RequestAsync<AudioStoragePermission>();
        }

        if (permission != PermissionStatus.Granted)
        {
            await _dialog.AlertAsync("Permission Denied",
                "Permission to read audio files was denied, so a folder cannot be scanned.", "OK");
            return;
        }
#endif

        try
        {
            var result = await FolderPicker.Default.PickAsync(default);
            if (!result.IsSuccessful)
            {
                _logger.LogDebug("Local folder pick cancelled or failed");
                return;
            }

            // Android returns a SAF tree URI ("/tree/primary:…"), which later scans can't open as a folder.
            var folderPath = AndroidStoragePath.ToFileSystemPath(result.Folder.Path);
            if (!Directory.Exists(folderPath))
            {
                await _dialog.AlertAsync("Folder Unavailable", "The selected folder could not be accessed on this device.", "OK");
                return;
            }
            BaseAudioFolderPath = folderPath;
            _logger.LogInformation("Local library folder picked: {Path}", LogRedactor.FileName(folderPath));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Local folder pick failed");
            await _dialog.AlertAsync("Error", $"Could not pick folder: {ex.Message}", "OK");
        }
    }

    [RelayCommand]
    private async Task ResetRjCacheAsync()
    {
        if (_mainViewModel.IsScanning)
        {
            await _dialog.AlertAsync("Scan in Progress", "Wait for the active library scan to finish before resetting the cache.", "OK");
            return;
        }

        bool confirm = await _dialog.ConfirmAsync("Reset Cache", "Are you sure you want to clear DLsite scraping cache? This will re-scrape info on next library scan.", "Yes", "No");
        if (confirm)
        {
            _logger.LogInformation("Resetting DLsite RJ works cache");
            _cacheService.ResetRjCache();
            _mainViewModel.RefreshFromCache();
            await _dialog.AlertAsync("Cache Cleared", "DLsite cache has been reset.", "OK");
            _logger.LogInformation("DLsite RJ works cache reset complete");
        }
        else
        {
            _logger.LogDebug("DLsite cache reset cancelled by user");
        }
    }

    [RelayCommand]
    private async Task ViewLogsAsync()
    {
        _logger.LogDebug("Opening log viewer page");
        await _navigation.GoToAsync(nameof(Views.LogViewerPage));
    }

    [RelayCommand]
    private async Task CopyLogsAsync()
    {
        try
        {
            await _logService.CopyLogsToClipboardAsync();
            _logger.LogInformation("Application logs copied to clipboard");
            await _dialog.AlertAsync("Copied", "Log content copied to clipboard.", "OK");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Copying logs to clipboard failed");
            await _dialog.AlertAsync("Copy Failed", $"Could not copy logs to clipboard: {ex.Message}", "OK");
        }
    }

    public void CheckBatteryStatus()
    {
#if ANDROID
        try
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(23))
            {
                var context = global::Android.App.Application.Context;
                var powerManager = (global::Android.OS.PowerManager?)context.GetSystemService(global::Android.Content.Context.PowerService);
                IsBatteryExempt = powerManager?.IsIgnoringBatteryOptimizations(context.PackageName) ?? false;
            }
            else
            {
                IsBatteryExempt = true;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Battery optimization status check failed");
            IsBatteryExempt = false;
        }
#else
        IsBatteryExempt = true;
#endif
    }

    [RelayCommand]
    private async Task RequestBatteryExemptionAsync()
    {
#if ANDROID
        try
        {
            _logger.LogInformation("Requesting battery optimization exemption");

            if (!OperatingSystem.IsAndroidVersionAtLeast(23))
            {
                await _dialog.AlertAsync("Not Required", "Battery exemptions are not required on your version of Android.", "OK");
                IsBatteryExempt = true;
                return;
            }

            var context = global::Android.App.Application.Context;
            var powerManager = (global::Android.OS.PowerManager?)context.GetSystemService(global::Android.Content.Context.PowerService);
            bool alreadyExempt = powerManager?.IsIgnoringBatteryOptimizations(context.PackageName) ?? false;

            if (alreadyExempt)
            {
                _logger.LogInformation("Battery optimization already exempt");
                await _dialog.AlertAsync("Battery Optimization", "App is already set to Unrestricted (ignoring battery optimization). It will run stably in the background!", "OK");
                IsBatteryExempt = true;
                return;
            }

            var intent = new global::Android.Content.Intent(global::Android.Provider.Settings.ActionRequestIgnoreBatteryOptimizations);
            intent.SetData(global::Android.Net.Uri.Parse($"package:{context.PackageName}"));
            intent.AddFlags(global::Android.Content.ActivityFlags.NewTask);
            context.StartActivity(intent);

            // StartActivity returns immediately, so give the system dialog time before re-checking.
            await Task.Delay(2000);
            CheckBatteryStatus();
            _logger.LogInformation("Battery exemption request completed — exempt: {Exempt}", IsBatteryExempt);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Battery exemption request failed");
            await _dialog.AlertAsync("Request Failed", $"Could not open Battery settings directly. Please manually set Battery to 'Unrestricted' in App Info: {ex.Message}", "OK");
        }
#else
        await _dialog.AlertAsync("Battery Optimization", "Not required on this platform.", "OK");
#endif
    }

    private void SyncDiscreetProperties()
    {
        var previousSuppress = _suppressInstantSave;
        _suppressInstantSave = true;
        try
        {
            IsDiscreetModeEnabled = _discreetMode.IsDiscreetModeEnabled;
            DiscreetScopeDisplay = DiscreetScopes.DisplayName(_discreetMode.DiscreetModeScope);
            MaskNsfwCoversInApp = _discreetMode.MaskNsfwCoversInApp;
            IsR18LockEnabled = _discreetMode.IsR18LockEnabled;
            AuthMethodDisplay = _discreetMode.PreferNativeBiometricLock ? AuthMethodNative : AuthMethodPin;
            OnPropertyChanged(nameof(CanLockR18Now));
        }
        finally
        {
            _suppressInstantSave = previousSuppress;
        }
    }

    private async Task RefreshPrivacyStatusAsync()
    {
        try
        {
            var nativeAvailable = await _discreetMode.IsNativeAuthAvailableAsync().ConfigureAwait(false);
            var hasPin = await _discreetMode.HasPinConfiguredAsync().ConfigureAwait(false);
            var nativeText = nativeAvailable ? "System authentication available" : "System authentication unavailable";
            var pinText = hasPin ? "Fallback PIN configured" : "No fallback PIN set";
            MainThread.BeginInvokeOnMainThread(() => PrivacyStatusText = $"{nativeText} \u00B7 {pinText}");
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Refreshing privacy status failed");
        }
    }

    partial void OnIsDiscreetModeEnabledChanged(bool value)
    {
        if (_suppressInstantSave) return;
        _discreetMode.SetDiscreetMode(value);
    }

    partial void OnDiscreetScopeDisplayChanged(string value)
    {
        if (_suppressInstantSave) return;
        _discreetMode.SetDiscreetScope(DiscreetScopes.FromDisplayName(value));
    }

    partial void OnMaskNsfwCoversInAppChanged(bool value)
    {
        if (_suppressInstantSave) return;
        _discreetMode.SetMaskNsfwCoversInApp(value);
    }

    partial void OnAuthMethodDisplayChanged(string value)
    {
        if (_suppressInstantSave) return;
        _discreetMode.SetPreferNativeBiometricLock(string.Equals(value, AuthMethodNative, StringComparison.Ordinal));
    }

    partial void OnIsR18LockEnabledChanged(bool value)
    {
        if (_suppressInstantSave || _updatingR18Lock) return;
        _ = ApplyR18LockChangeAsync(value);
    }

    private async Task ApplyR18LockChangeAsync(bool enable)
    {
        _updatingR18Lock = true;
        try
        {
            var ok = await _discreetMode.SetR18LockEnabledAsync(enable);
            if (!ok)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    _suppressInstantSave = true;
                    IsR18LockEnabled = _discreetMode.IsR18LockEnabled;
                    _suppressInstantSave = false;
                });
            }
            await RefreshPrivacyStatusAsync();
            MainThread.BeginInvokeOnMainThread(() =>
            {
                OnPropertyChanged(nameof(CanLockR18Now));
                OnPropertyChanged(nameof(SecureStorageWarning));
                OnPropertyChanged(nameof(IsSecureStorageWarningVisible));
            });
        }
        finally
        {
            _updatingR18Lock = false;
        }
    }

    [RelayCommand]
    private async Task ConfigureR18PinAsync()
    {
        var saved = await _discreetMode.SetOrChangePinAsync();
        await RefreshPrivacyStatusAsync();
        MainThread.BeginInvokeOnMainThread(() =>
        {
            OnPropertyChanged(nameof(SecureStorageWarning));
            OnPropertyChanged(nameof(IsSecureStorageWarningVisible));
        });
        if (saved)
            await _dialog.AlertAsync("PIN Saved", "Your R-18 fallback PIN has been securely saved.", "OK");
    }

    [RelayCommand]
    private void LockR18Now()
    {
        _discreetMode.LockR18();
        OnPropertyChanged(nameof(CanLockR18Now));
    }
}
