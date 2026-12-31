# Writing an extension

An extension is a folder with a small program of your own, in any language. Dinamik runs it now and then and shows what it prints. It is a separate process, so a broken extension cannot take the island down.

1. In Dinamik's settings, under **Extensions**, press **Open folder**.
2. Make a folder in it with a file called `extension.json`, or copy [the example](../examples/extensions/disk-space) there.
3. Press **Look again** and turn the extension on. New extensions are always off.

> An extension runs with your own rights and can do anything you can. Turn on only what you trust.

## extension.json

| Field | Meaning |
|---|---|
| `name` | Shown in the settings |
| `description` | Shown under the name |
| `icon` | Code of a [Segoe Fluent icon](https://learn.microsoft.com/windows/apps/design/iconography/segoe-ui-symbol-font), such as `"EDA2"` |
| `command` | The program to run: a file in the folder, or one Windows can find |
| `arguments` | A list of arguments |
| `interval` | Seconds between two runs, at least 5 (60 if left out) |

## What to print

One JSON object in UTF-8, within 15 seconds. Everything is optional.

```json
{ "title": "C: 120 GB free", "text": "512 GB in total", "progress": 0.77, "link": "https://example.com", "notify": "The disk is almost full" }
```

`progress` (0 to 1) draws a bar, `link` opens in the browser when the card is clicked, and `notify` appears as a notice each time it changes, though not on the first run.

The program starts in its own folder. The environment variable `DINAMIK_LANGUAGE` holds `tr` or `en`.
