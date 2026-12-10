# Privacy

SoundType is designed as a local-only keyboard sound utility.

It does not record what you type. It does not save typed words, typed characters, or key history. It does not send keystrokes anywhere.

SoundType listens for keyboard events only so it can play a sound when a key is pressed. Settings may store key names used for configuration, such as excluded keys, and app process names used for app-specific rules.

If SoundType hits an unexpected internal error, it writes a local diagnostic entry (error type, message and stack trace) to `%AppData%\SoundType\error.log`. The log never contains keystrokes or typed text, is capped in size, and is never uploaded.

No account is required.
No cloud service is required.
No telemetry is enabled by default.
