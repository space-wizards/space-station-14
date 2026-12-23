using Content.Shared.CCVar;
using Robust.Client.Audio;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Audio.Sources;
using Robust.Shared.Configuration;

namespace Content.Client.Audio;

public sealed partial class AudioUIController : UIController
{
    [Dependency] private IAudioManager _audioManager = default!;
    [Dependency] private IConfigurationManager _configManager = default!;
    [Dependency] private IResourceCache _cache = default!;

    private float _interfaceVolume;
    private IAudioSource? _clickSource;
    private IAudioSource? _hoverSource;

    private const float ClickCoef = 0.25f;
    private const float HoverCoef = 0.05f;

    public override void Initialize()
    {
        base.Initialize();

        /*
         * This exists to load UI sounds outside of the game sim.
         */

        // No unsub coz never shuts down until program exit.
        _configManager.OnValueChanged(CCVars.UIClickSound, SetClickSound, true);
        _configManager.OnValueChanged(CCVars.UIHoverSound, SetHoverSound, true);

        _configManager.OnValueChanged(CCVars.InterfaceVolume, SetInterfaceVolume, true);
    }

    private void SetInterfaceVolume(float obj)
    {
        _interfaceVolume = obj;

        if (_clickSource != null)
        {
            _clickSource.Volume = ClickCoef * _interfaceVolume;
        }

        if (_hoverSource != null)
        {
            _hoverSource.Volume = HoverCoef * _interfaceVolume;
        }
    }

    private void SetClickSound(string value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            var resource = GetSoundOrFallback(value, CCVars.UIClickSound.DefaultValue);
            var source =
                _audioManager.CreateAudioSource(resource);

            if (source != null)
            {
                source.Volume = ClickCoef * _interfaceVolume;
                source.Global = true;
            }

            _clickSource = source;
            UIManager.SetClickSound(source);
        }
        else
        {
            UIManager.SetClickSound(null);
        }
    }

    private void SetHoverSound(string value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            var hoverResource = GetSoundOrFallback(value, CCVars.UIHoverSound.DefaultValue);
            var hoverSource =
                _audioManager.CreateAudioSource(hoverResource);

            if (hoverSource != null)
            {
                hoverSource.Volume = HoverCoef * _interfaceVolume;
                hoverSource.Global = true;
            }

            _hoverSource = hoverSource;
            UIManager.SetHoverSound(hoverSource);
        }
        else
        {
            UIManager.SetHoverSound(null);
        }
    }

    private AudioResource GetSoundOrFallback(string path, string fallback)
    {
        if (!_cache.TryGetResource(path, out AudioResource? resource))
            return _cache.GetResource<AudioResource>(fallback);

        return resource;
    }
}
