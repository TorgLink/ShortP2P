using Microsoft.Extensions.Logging;
using ShortP2P.Auth;
using ShortP2P.Client.Data;
using ShortP2P.Client.Services;
using ShortP2P.Client.Services.MessengerServers;
using ShortP2P.MauiApp.Voice;
using ShortP2P.MessengerServer.Contracts.Dtos.Calls;

namespace ShortP2P.MauiApp;

/// <summary>
///     Experimental server-relay call screen. The callee must be on this screen for the first slice because
///     incoming invites are polled here; P2P and global ringing are next steps.
/// </summary>
public sealed class CallPage : ContentPage
{
    private readonly ChatRepository _repo;
    private readonly UserP2pRuntime _runtime;
    private readonly VoiceCallCoordinator _calls;
    private readonly ILogger<CallPage> _logger;

    private readonly Label _peerLabel = new() { FontSize = 16, FontAttributes = FontAttributes.Bold };
    private readonly Label _statusLabel = new() { FontSize = 16, LineBreakMode = LineBreakMode.WordWrap };
    private readonly Label _detailLabel = new() { FontSize = 12, TextColor = Colors.Gray, LineBreakMode = LineBreakMode.WordWrap };
    private readonly Label _audioLabel = new() { FontSize = 12, TextColor = Colors.Gray, LineBreakMode = LineBreakMode.WordWrap };
    private readonly Picker _policyPicker = new() { Title = "Voice bitrate policy" };
    private readonly Button _callButton = new() { Text = "Call" };
    private readonly Button _acceptButton = new() { Text = "Accept", IsVisible = false };
    private readonly Button _rejectButton = new() { Text = "Reject", IsVisible = false };
    private readonly Button _hangUpButton = new() { Text = "Hang up", IsVisible = false };
    private readonly Button _lowerButton = new() { Text = "Lower 2 kbit/s", IsVisible = false };
    private readonly Button _raiseButton = new() { Text = "Raise 2 kbit/s", IsVisible = false };

    private ChatEntity? _chat;
    private string _peerNetworkId = "";
    private CancellationTokenSource? _lifetime;
    private Task? _pollTask;
    private VoiceCallServerCandidate? _candidate;
    private MessengerServerConnection? _connection;
    private string? _callId;
    private CallStateResponse? _lastState;
    private IncomingVoiceCall? _incoming;
    private VoiceCallMediaTransport? _transport;
    private IVoiceCallAudioEngine? _audio;
    private bool _mediaStarted;
    private bool _mediaStarting;
    private bool _mediaStartFailed;
    private bool _busy;
    private int _appliedBitrate;
    private CallRatePolicy _policy = CallRatePolicy.Dynamic;
    private int _initialBitrate = 8;

    public CallPage(
        ChatRepository repo,
        UserP2pRuntime runtime,
        VoiceCallCoordinator calls,
        ILogger<CallPage> logger)
    {
        _repo = repo;
        _runtime = runtime;
        _calls = calls;
        _logger = logger;
        Title = "Voice call (experimental)";
        _policyPicker.Items.Add("Dynamic (6–12 kbit/s)");
        _policyPicker.Items.Add("Ultra economy (fixed 6 kbit/s)");
        _policyPicker.SelectedIndex = 0;
        _policyPicker.SelectedIndexChanged += OnPolicyChanged;
        _callButton.Clicked += OnCallClicked;
        _acceptButton.Clicked += OnAcceptClicked;
        _rejectButton.Clicked += OnRejectClicked;
        _hangUpButton.Clicked += OnHangUpClicked;
        _lowerButton.Clicked += OnLowerClicked;
        _raiseButton.Clicked += OnRaiseClicked;

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    _peerLabel,
                    new Label
                    {
                        Text = "Server-relay prototype. Open this screen on both devices. P2P direct mode is the next slice.",
                        FontSize = 12,
                        TextColor = Colors.Gray
                    },
                    _statusLabel,
                    _detailLabel,
                    new Label { Text = "Bitrate policy", FontSize = 12 },
                    _policyPicker,
                    new HorizontalStackLayout
                    {
                        Spacing = 8,
                        Children = { _callButton, _acceptButton, _rejectButton, _hangUpButton }
                    },
                    new HorizontalStackLayout
                    {
                        Spacing = 8,
                        Children = { _lowerButton, _raiseButton }
                    },
                    _audioLabel
                }
            }
        };
    }

    public int ChatId { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            var chat = await _repo.GetChatAsync(ChatId).ConfigureAwait(true);
            if (chat is null)
            {
                await DisplayAlert("Call", "Chat not found.", "OK").ConfigureAwait(true);
                await Navigation.PopAsync().ConfigureAwait(true);
                return;
            }

            _chat = chat;
            _peerNetworkId = chat.PeerNetworkIdShort;
            _peerLabel.Text = chat.PeerNickname;
            _statusLabel.Text = "Idle. Press Call or wait for an invite.";
            _detailLabel.Text = "Voice: Opus 6–12 kbit/s per direction; server relay uses 60 ms frames.";
            _audioLabel.Text = "Audio: on-device capture/playback; AEC/NS on device. NS level comes from P2P routing settings.";
            _lifetime = new CancellationTokenSource();
            _pollTask = Task.Run(() => PollLoopAsync(_lifetime.Token));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Call page appear failed");
            _statusLabel.Text = ex.Message;
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _lifetime?.Cancel();
        _ = CleanupAsync();
    }

    private void OnPolicyChanged(object? sender, EventArgs e)
    {
        if (_callId is not null)
            return;
        _policy = _policyPicker.SelectedIndex == 1 ? CallRatePolicy.UltraEconomy : CallRatePolicy.Dynamic;
        _initialBitrate = _policy == CallRatePolicy.UltraEconomy ? 6 : 8;
    }

    private async Task PollLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (_incoming is null && _connection is null && _callId is null)
                {
                    var incoming = await _calls.PollIncomingAsync(_peerNetworkId, cancellationToken).ConfigureAwait(false);
                    if (incoming is not null)
                    {
                        _incoming = incoming;
                        await MainThread.InvokeOnMainThreadAsync(() =>
                        {
                            _statusLabel.Text = $"Incoming call from {_peerNetworkId}";
                            _detailLabel.Text = $"Server: {incoming.Connection.Entity.BaseUrl} · policy {incoming.Invite.RatePolicy} · {incoming.Invite.BitrateKbps} kbit/s";
                            _acceptButton.IsVisible = true;
                            _rejectButton.IsVisible = true;
                            _callButton.IsEnabled = false;
                        }).ConfigureAwait(false);
                    }
                }
                else if (_connection is not null && _callId is not null)
                {
                    var state = await _calls.GetStateAsync(_connection, _callId, cancellationToken).ConfigureAwait(false);
                    await MainThread.InvokeOnMainThreadAsync(() => ApplyStateAsync(state)).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Call polling failed");
                if (_connection is not null && _callId is not null)
                    await MainThread.InvokeOnMainThreadAsync(() => _statusLabel.Text = $"Call state error: {ex.Message}").ConfigureAwait(false);
            }

            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(600), cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ApplyStateAsync(CallStateResponse state)
    {
        _lastState = state;
        if (state.State == CallState.Accepted && !_mediaStarted && !_mediaStarting && !_mediaStartFailed)
        {
            _statusLabel.Text = "Accepted. Starting audio…";
            await StartMediaAsync(state).ConfigureAwait(true);
            return;
        }

        if (state.State is CallState.Rejected or CallState.Failed or CallState.Ended)
        {
            await StopMediaAsync().ConfigureAwait(true);
            _statusLabel.Text = state.State switch
            {
                CallState.Rejected => "Call rejected." + (state.Reason is null ? "" : $" {state.Reason}"),
                CallState.Failed => "Call failed." + (state.Reason is null ? "" : $" {state.Reason}"),
                _ => "Call ended." + (state.Reason is null ? "" : $" {state.Reason}")
            };
            _detailLabel.Text = $"Server: {_connection?.Entity.BaseUrl ?? "—"} · call {state.CallId}";
            ResetButtons();
            _connection = null;
            _callId = null;
            _candidate = null;
            _lastState = null;
            _incoming = null;
            return;
        }

        if (state.State == CallState.Accepted && _mediaStarted)
        {
            if (state.BitrateKbps != _appliedBitrate)
            {
                _appliedBitrate = state.BitrateKbps;
                _audio?.SetBitrateKbps(state.BitrateKbps);
            }

            _statusLabel.Text = "In call";
            _detailLabel.Text = $"Server: {_connection?.Entity.BaseUrl} · {state.BitrateKbps} kbit/s per direction · gen {state.Generation}";
            _hangUpButton.IsVisible = true;
            _lowerButton.IsVisible = state.RatePolicy == CallRatePolicy.Dynamic && state.BitrateKbps > 6;
            _raiseButton.IsVisible = state.RatePolicy == CallRatePolicy.Dynamic && state.BitrateKbps < 12;
            _callButton.IsEnabled = false;
            _acceptButton.IsVisible = false;
            _rejectButton.IsVisible = false;
            _policyPicker.IsEnabled = false;
        }
    }

    private async Task StartMediaAsync(CallStateResponse state)
    {
        if (_mediaStarted || _mediaStarting || _mediaStartFailed || state.Relay is null)
            return;

        _mediaStarting = true;
        try
        {
            _audio = VoiceCallAudioEngineFactory.Create();
            if (!_audio.IsSupported)
            {
                _statusLabel.Text = "Audio path is not implemented on this platform in the prototype.";
                _mediaStartFailed = true;
                return;
            }

            _audio.EncodedFrameReady += OnEncodedFrameReady;
            _audio.AudioError += OnAudioError;
            _transport = new VoiceCallMediaTransport();
            _transport.Start(state.Relay, frame => _audio?.EnqueueEncodedFrame(frame));
            await _audio.StartAsync(new VoiceCallAudioOptions
            {
                BitrateKbps = state.BitrateKbps,
                FrameMs = state.FrameMs,
                NoiseSuppressionLevel = _runtime.Settings.VoiceNoiseSuppressionLevel.ToAudioEngineLevel(),
                EchoCancellationEnabled = true
            }).ConfigureAwait(true);
            _mediaStarted = true;
            _appliedBitrate = state.BitrateKbps;
            _statusLabel.Text = "In call";
            _audioLabel.Text = $"On-device audio · Opus {state.BitrateKbps} kbit/s · {state.FrameMs} ms · AEC on · NS {_runtime.Settings.VoiceNoiseSuppressionLevel}";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Call media start failed");
            _statusLabel.Text = $"Audio start failed: {ex.Message}";
            await StopMediaAsync().ConfigureAwait(true);
            _mediaStartFailed = true;
        }
        finally
        {
            _mediaStarting = false;
        }
    }

    private void OnEncodedFrameReady(byte[] frame)
    {
        var transport = _transport;
        if (transport is null)
            return;
        _ = SendFrameAsync(transport, frame);
    }

    private async Task SendFrameAsync(VoiceCallMediaTransport transport, byte[] frame)
    {
        try
        {
            await transport.SendFrameAsync(frame).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Call audio send failed");
        }
    }

    private void OnAudioError(string message)
    {
        _ = MainThread.InvokeOnMainThreadAsync(() =>
        {
            _statusLabel.Text = $"Audio error: {message}";
            _audioLabel.Text = $"Audio error: {message}";
        });
    }

    private async Task StopMediaAsync()
    {
        if (_audio is not null)
        {
            _audio.EncodedFrameReady -= OnEncodedFrameReady;
            _audio.AudioError -= OnAudioError;
            try
            {
                await _audio.StopAsync().ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Call audio stop failed");
            }

            await _audio.DisposeAsync().ConfigureAwait(true);
            _audio = null;
        }

        if (_transport is not null)
        {
            await _transport.DisposeAsync().ConfigureAwait(true);
            _transport = null;
        }

        _mediaStarted = false;
        _mediaStartFailed = false;
        _appliedBitrate = 0;
    }

    private async void OnCallClicked(object? sender, EventArgs e)
    {
        if (_busy || _callId is not null || _incoming is not null)
            return;
        _busy = true;
        try
        {
            _statusLabel.Text = "Looking for a common server with a free relay…";
            var candidates = await _calls.GetServerCandidatesAsync(_peerNetworkId).ConfigureAwait(true);
            if (candidates.Count == 0)
            {
                _statusLabel.Text = "No common server with free relay capacity, or peer is offline.";
                return;
            }

            _candidate = candidates[0];
            var candidate = _candidate;
            _statusLabel.Text = $"Calling via {candidate.Connection.Entity.BaseUrl} (free relays: {candidate.Capacity.FreeRelays})…";
            var callId = Guid.NewGuid().ToString("N");
            var state = await _calls.InviteAsync(candidate, new CallInviteRequest
            {
                CallId = callId,
                TargetNetworkId = _peerNetworkId,
                Mode = CallMode.Server,
                RatePolicy = _policy,
                BitrateKbps = _initialBitrate,
                FrameMs = 60
            }).ConfigureAwait(true);
            _callId = callId;
            _connection = candidate.Connection;
            _lastState = state;
            _statusLabel.Text = "Ringing…";
            _detailLabel.Text = $"Server: {candidate.Connection.Entity.BaseUrl} · free relays before call: {candidate.Capacity.FreeRelays}";
            _hangUpButton.IsVisible = true;
            _callButton.IsEnabled = false;
            _policyPicker.IsEnabled = false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Call invite failed");
            _statusLabel.Text = $"Could not invite: {ex.Message}";
            _callId = null;
            _connection = null;
            _candidate = null;
        }
        finally
        {
            _busy = false;
        }
    }

    private async void OnAcceptClicked(object? sender, EventArgs e)
    {
        if (_busy || _incoming is null)
            return;
        _busy = true;
        try
        {
            var incoming = _incoming;
            _connection = incoming.Connection;
            _callId = incoming.Invite.CallId;
            _statusLabel.Text = "Accepting…";
            var state = await _calls.AcceptAsync(incoming).ConfigureAwait(true);
            _lastState = state;
            _incoming = null;
            _acceptButton.IsVisible = false;
            _rejectButton.IsVisible = false;
            _detailLabel.Text = $"Server: {_connection.Entity.BaseUrl} · {state.BitrateKbps} kbit/s";
            if (state.State == CallState.Accepted)
                await StartMediaAsync(state).ConfigureAwait(true);
            else
                _statusLabel.Text = state.State == CallState.Failed ? $"Call failed: {state.Reason}" : "Call not accepted.";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Call accept failed");
            _statusLabel.Text = $"Could not accept: {ex.Message}";
        }
        finally
        {
            _busy = false;
        }
    }

    private async void OnRejectClicked(object? sender, EventArgs e)
    {
        if (_busy || _incoming is null)
            return;
        _busy = true;
        try
        {
            await _calls.RejectAsync(_incoming, "Declined").ConfigureAwait(true);
            _incoming = null;
            _statusLabel.Text = "Call declined.";
            ResetButtons();
        }
        catch (Exception ex)
        {
            _statusLabel.Text = $"Could not reject: {ex.Message}";
        }
        finally
        {
            _busy = false;
        }
    }

    private async void OnHangUpClicked(object? sender, EventArgs e)
    {
        if (_busy)
            return;
        _busy = true;
        try
        {
            await EndCurrentCallAsync().ConfigureAwait(true);
            _statusLabel.Text = "Call ended.";
            ResetButtons();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Call end request failed");
            await StopMediaAsync().ConfigureAwait(true);
            _statusLabel.Text = "Call ended locally.";
            ResetButtons();
        }
        finally
        {
            _busy = false;
        }
    }

    private async void OnLowerClicked(object? sender, EventArgs e) => await ChangeRateAsync(-2).ConfigureAwait(true);

    private async void OnRaiseClicked(object? sender, EventArgs e) => await ChangeRateAsync(+2).ConfigureAwait(true);

    private async Task ChangeRateAsync(int delta)
    {
        if (_busy || _lastState is null || _connection is null || _callId is null ||
            _lastState.State != CallState.Accepted || _lastState.RatePolicy != CallRatePolicy.Dynamic)
            return;
        var next = Math.Clamp(_lastState.BitrateKbps + delta, 6, 12);
        if (next == _lastState.BitrateKbps)
            return;
        _busy = true;
        try
        {
            var state = await _calls.ChangeRateAsync(_connection, _callId, _lastState.Generation, next).ConfigureAwait(true);
            _lastState = state;
            _appliedBitrate = state.BitrateKbps;
            _audio?.SetBitrateKbps(state.BitrateKbps);
            _detailLabel.Text = $"Server: {_connection.Entity.BaseUrl} · {state.BitrateKbps} kbit/s per direction · gen {state.Generation}";
            _lowerButton.IsVisible = state.BitrateKbps > 6;
            _raiseButton.IsVisible = state.BitrateKbps < 12;
        }
        catch (Exception ex)
        {
            _statusLabel.Text = $"Rate change failed: {ex.Message}";
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task EndCurrentCallAsync()
    {
        if (_connection is not null && _callId is not null)
        {
            try
            {
                await _calls.EndAsync(_connection, _callId).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "End call failed");
            }
        }

        await StopMediaAsync().ConfigureAwait(true);
        _connection = null;
        _callId = null;
        _candidate = null;
        _lastState = null;
        _incoming = null;
    }

    private void ResetButtons()
    {
        _callButton.IsEnabled = true;
        _callButton.IsVisible = true;
        _acceptButton.IsVisible = false;
        _rejectButton.IsVisible = false;
        _hangUpButton.IsVisible = false;
        _lowerButton.IsVisible = false;
        _raiseButton.IsVisible = false;
        _policyPicker.IsEnabled = true;
        _mediaStartFailed = false;
        _mediaStarting = false;
    }

    private async Task CleanupAsync()
    {
        try
        {
            await EndCurrentCallAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Call cleanup failed");
        }
    }
}
