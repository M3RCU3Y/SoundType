# Privacy

SoundType is designed as a local-only keyboard sound utility.

It does not record what you type. It does not save typed words, typed characters, or key history. It does not send keystrokes anywhere.

The global keyboard hook handles key events for sound playback. Typing Lab displays practice text entered directly into its own field and calculates speed, character count and optional phrase accuracy locally. The key guide compares the current field with a built-in phrase in memory. It clears that field when you leave the page, minimize or hide the window. Settings may store key names used for configuration, such as excluded keys, and app process names used for app-specific rules.

**Save demo as WAV…** renders a fixed sequence of synthetic keystrokes from the chosen pack. It uses the current mix and optional Enter bell. The export never reads practice text, key history, microphone input or desktop audio.

App Rules keeps up to 20 recently observed external process names and up to 30 minutes of app-switch activity in memory. This session history disappears when SoundType exits. Only the rules you save go into settings.

If SoundType hits an unexpected internal error, it writes a local diagnostic entry (error type, message and stack trace) to `%AppData%\SoundType\error.log`. The log never contains keystrokes or typed text, is capped in size, and is never uploaded.

No account is required.
No cloud service is required.
No telemetry is enabled by default.
