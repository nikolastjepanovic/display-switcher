using System.Runtime.InteropServices;

namespace DisplaySwitcher.Windows.Audio;

/// <summary>
/// Keeps the user's default sound output when displays change.
///
/// Problem: turning on a TV or monitor with speakers (HDMI/DisplayPort audio) makes Windows
/// switch the default playback device to it; turning it off switches again.
///
/// Approach: remember the default playback device while nothing is happening. When a
/// display change occurs, open a short "guard" window. If Windows changes the default
/// playback device during that window and the remembered device is still available,
/// switch back to it. Changes the user makes outside the guard window are simply
/// remembered as the new preference.
///
/// All COM work runs on thread-pool (MTA) threads; notification callbacks never block.
/// </summary>
public sealed class AudioOutputKeeper : IDisposable
{
    private static readonly TimeSpan GuardDuration = TimeSpan.FromSeconds(10);

    private readonly Action<string> _log;
    private readonly object _gate = new();
    private IMMDeviceEnumerator? _enumerator;
    private NotificationClient? _client;
    private string? _rememberedId;
    private DateTime _guardUntil = DateTime.MinValue;
    private bool _restoring;
    private bool _disposed;

    public AudioOutputKeeper(Action<string>? log = null)
    {
        _log = log ?? (_ => { });
    }

    /// <summary>When false, changes are only observed, never reverted.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Raised (on a background thread) after the default output was put back. Argument: device name.</summary>
    public event EventHandler<string>? Restored;

    /// <summary>Starts listening. Safe to call once; failures are logged and the feature stays off.</summary>
    public Task StartAsync() => Task.Run(() =>
    {
        try
        {
            lock (_gate)
            {
                if (_disposed || _enumerator is not null)
                {
                    return;
                }

                _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                _rememberedId = GetDefaultId(_enumerator);
                _client = new NotificationClient(this);
                int hr = _enumerator.RegisterEndpointNotificationCallback(_client);
                _log($"Audio keeper started (hr={hr}), default output: {DescribeDevice(_rememberedId)}");
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            _log($"Audio keeper unavailable: {ex.Message}");
        }
    });

    /// <summary>Call whenever displays are about to change or just changed.</summary>
    public void NoteDisplayChange()
    {
        lock (_gate)
        {
            _guardUntil = DateTime.UtcNow + GuardDuration;
        }
    }

    private void OnDefaultChanged(string? newId)
    {
        string? target;
        lock (_gate)
        {
            if (_disposed || _restoring)
            {
                return;
            }

            bool guarded = DateTime.UtcNow < _guardUntil;
            if (!Enabled || !guarded || _rememberedId is null || newId == _rememberedId)
            {
                // Outside a display change (or disabled): this is the user's choice.
                _rememberedId = newId;
                return;
            }

            target = _rememberedId;
            _restoring = true;
        }

        // Never call back into the audio stack from inside the notification callback.
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(300).ConfigureAwait(false);
                if (!IsActive(target))
                {
                    lock (_gate)
                    {
                        _rememberedId = newId; // The old device is gone, accept Windows' choice.
                    }

                    return;
                }

                if (SetDefault(target!))
                {
                    string name = DescribeDevice(target);
                    _log($"Default audio output switched by Windows to {DescribeDevice(newId)}; restored {name}.");
                    Restored?.Invoke(this, name);
                }
            }
            catch (Exception ex) when (ex is COMException or InvalidCastException)
            {
                _log($"Restoring audio output failed: {ex.Message}");
            }
            finally
            {
                lock (_gate)
                {
                    _restoring = false;
                }
            }
        });
    }

    private static string? GetDefaultId(IMMDeviceEnumerator enumerator)
    {
        if (enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Console, out var device) != 0 || device is null)
        {
            return null;
        }

        try
        {
            return device.GetId(out var id) == 0 ? id : null;
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    private bool IsActive(string? id)
    {
        if (id is null || _enumerator is null)
        {
            return false;
        }

        if (_enumerator.GetDevice(id, out var device) != 0 || device is null)
        {
            return false;
        }

        try
        {
            return device.GetState(out uint state) == 0 && (state & AudioNative.DEVICE_STATE_ACTIVE) != 0;
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    private static bool SetDefault(string id)
    {
        var policy = (IPolicyConfig)new PolicyConfigComObject();
        try
        {
            bool ok = true;
            foreach (var role in new[] { ERole.Console, ERole.Multimedia, ERole.Communications })
            {
                ok &= policy.SetDefaultEndpoint(id, role) == 0;
            }

            return ok;
        }
        finally
        {
            Marshal.ReleaseComObject(policy);
        }
    }

    /// <summary>Friendly name of an endpoint, e.g. "Speakers (Realtek(R) Audio)".</summary>
    private string DescribeDevice(string? id)
    {
        if (id is null || _enumerator is null || _enumerator.GetDevice(id, out var device) != 0 || device is null)
        {
            return "none";
        }

        try
        {
            if (device.OpenPropertyStore(AudioNative.STGM_READ, out var store) != 0 || store is null)
            {
                return id;
            }

            try
            {
                var key = AudioNative.FriendlyNameKey;
                if (store.GetValue(ref key, out var value) != 0)
                {
                    return id;
                }

                try
                {
                    const ushort VT_LPWSTR = 31;
                    return value.vt == VT_LPWSTR ? Marshal.PtrToStringUni(value.p) ?? id : id;
                }
                finally
                {
                    AudioNative.PropVariantClear(ref value);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(store);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                if (_enumerator is not null && _client is not null)
                {
                    _enumerator.UnregisterEndpointNotificationCallback(_client);
                }
            }
            catch (COMException)
            {
            }

            if (_enumerator is not null)
            {
                Marshal.ReleaseComObject(_enumerator);
                _enumerator = null;
            }

            _client = null;
        }
    }

    /// <summary>COM callback object. Must return quickly and never block.</summary>
    private sealed class NotificationClient(AudioOutputKeeper owner) : IMMNotificationClient
    {
        public int OnDefaultDeviceChanged(EDataFlow flow, ERole role, string? defaultDeviceId)
        {
            if (flow == EDataFlow.Render && role == ERole.Console)
            {
                owner.OnDefaultChanged(defaultDeviceId);
            }

            return 0;
        }

        public int OnDeviceStateChanged(string deviceId, uint newState) => 0;

        public int OnDeviceAdded(string deviceId) => 0;

        public int OnDeviceRemoved(string deviceId) => 0;

        public int OnPropertyValueChanged(string deviceId, PROPERTYKEY key) => 0;
    }
}
