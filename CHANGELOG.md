# Changelog

## 0.2.19 (2026-12-23)

### What's new

- ScreenPinNotes now asks before opening programs, scripts, and shortcuts from note links and file chips. The prompt shows the file name and full path. **Cancel** is the default.
- Under **Settings → Behavior**, use **Register local file** and turn on **Skip prompts for registered files** to skip the prompt for specific files in your own notes. This option is off by default.
- Changed files require confirmation until you register them again. Shortcuts, network files, and links from external notes still prompt.

### Security

- Updated YamlDotNet to 18.1.2 to address [CVE-2026-142212](https://github.com/advisories/GHSA-r5w3-c3gf-w53h), which could cause the app to close unexpectedly when reading a malformed YAML header.

## Earlier versions

For 0.2.18 and earlier, see [Releases](https://github.com/umineko73/ScreenPinNotes/releases).
