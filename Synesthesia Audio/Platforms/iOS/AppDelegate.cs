using AVFoundation;
using Foundation;
using MediaPlayer;
using Microsoft.Extensions.Logging;
using UIKit;

namespace Synesthesia_Audio;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
	private NSObject? _interruptionObserver;
	private NSObject? _routeChangeObserver;

	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

	public override bool FinishedLaunching(UIApplication application, NSDictionary launchOptions)
	{
		var session = AVAudioSession.SharedInstance();
		session.SetCategory(AVAudioSession.CategoryPlayback, out var categoryError);
		if (categoryError != null)
			Services.Logging.AppLog.Get<AppDelegate>().LogWarning("iOS AVAudioSession SetCategory failed: {Error}", categoryError.LocalizedDescription);

		session.SetActive(true, out var activeError);
		if (activeError != null)
			Services.Logging.AppLog.Get<AppDelegate>().LogWarning("iOS AVAudioSession SetActive failed: {Error}", activeError.LocalizedDescription);

		_interruptionObserver = AVAudioSession.Notifications.ObserveInterruption((_, args) =>
		{
			var audio = IPlatformApplication.Current?.Services?.GetService<Services.AudioService>();
			if (audio == null) return;
			if (args.InterruptionType == AVAudioSessionInterruptionType.Began)
				audio.PauseForFocusLoss();
			else if (args.InterruptionType == AVAudioSessionInterruptionType.Ended &&
			         args.Option == AVAudioSessionInterruptionOptions.ShouldResume)
				audio.ResumeAfterFocusGain();
		});

		_routeChangeObserver = AVAudioSession.Notifications.ObserveRouteChange((_, args) =>
		{
			if (args.Reason == AVAudioSessionRouteChangeReason.OldDeviceUnavailable)
			{
				var audio = IPlatformApplication.Current?.Services?.GetService<Services.AudioService>();
				MainThread.BeginInvokeOnMainThread(() => audio?.Pause());
			}
		});

		var commandCenter = MPRemoteCommandCenter.Shared;

		commandCenter.PlayCommand.Enabled = true;
		commandCenter.PlayCommand.AddTarget(_ => InvokeAudio(a => a.Play()));

		commandCenter.PauseCommand.Enabled = true;
		commandCenter.PauseCommand.AddTarget(_ => InvokeAudio(a => a.Pause()));

		commandCenter.TogglePlayPauseCommand.Enabled = true;
		commandCenter.TogglePlayPauseCommand.AddTarget(_ => InvokeAudio(a => a.TogglePlayPause()));

		commandCenter.NextTrackCommand.Enabled = true;
		commandCenter.NextTrackCommand.AddTarget(_ => InvokeAudio(a => a.PlayNext()));

		commandCenter.PreviousTrackCommand.Enabled = true;
		commandCenter.PreviousTrackCommand.AddTarget(_ => InvokeAudio(a => a.PlayPrevious()));

		commandCenter.ChangePlaybackPositionCommand.Enabled = true;
		commandCenter.ChangePlaybackPositionCommand.AddTarget(evt =>
		{
			if (evt is MPChangePlaybackPositionCommandEvent posEvent)
				return InvokeAudio(a => a.SeekTo(TimeSpan.FromSeconds(posEvent.PositionTime)));
			return MPRemoteCommandHandlerStatus.CommandFailed;
		});

		return base.FinishedLaunching(application, launchOptions);
	}

	private static MPRemoteCommandHandlerStatus InvokeAudio(Action<Services.AudioService> action)
	{
		var audioService = IPlatformApplication.Current?.Services?.GetService<Services.AudioService>();
		if (audioService == null) return MPRemoteCommandHandlerStatus.CommandFailed;
		MainThread.BeginInvokeOnMainThread(() => action(audioService));
		return MPRemoteCommandHandlerStatus.Success;
	}
}
