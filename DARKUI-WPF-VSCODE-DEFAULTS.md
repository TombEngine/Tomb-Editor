# VS Code colour defaults - extraction notes

Source: microsoft/vscode, main, commit 42fb26898829b207a2f2da1565350186873ed053 (resolved via the GitHub API on 2026-12-05), MIT license.
Files: src/vs/platform/theme/common/colors/*.ts, src/vs/platform/theme/common/colorUtils.ts, src/vs/base/common/color.ts (Color semantics), src/vs/workbench/common/theme.ts.

Extraction: every registerColor(id, defaults, ...) call was parsed with a small tokenizer/expression parser (not regex on values). Total 462 keys.

## Keys per file

- theme.ts: 202
- editorColors.ts: 96
- inputColors.ts: 48
- listColors.ts: 36
- baseColors.ts: 19
- miscColors.ts: 16
- minimapColors.ts: 11
- quickpickColors.ts: 10
- chartsColors.ts: 8
- menuColors.ts: 7
- confettiColors.ts: 6
- searchColors.ts: 3

editorColors.ts, chartsColors.ts, minimapColors.ts, searchColors.ts and confettiColors.ts were included in full (extra to the brief) because they hold requested keys (editor.*, editorWidget.*, editorError/Warning/Info.*, widget.*) and are referenced by other defaults; filter on the `file` field to drop them.
53 keys have null in all four themes (no default; e.g. selection.background): treat as unset.

## Value grammar

- "#RRGGBB" or "#RRGGBBAA" (upper-case hex; source case is not preserved). Color.white/black/blue/cyan/transparent and new Color(new RGBA(r,g,b,a)) were resolved to hex (alpha = round(a*255)). Color.fromHex(x).transparent(f) is written as transparent(#x, f).
- "@some.colorId" reference to another registered key (all references resolve inside this file set).
- Function forms: transparent, lighten, darken, withOpacity, opaque, oneOf, lessProminent, ifDefinedThenElse, mix (see below). Arguments are values in this same grammar or plain numbers.
- null means no default for that theme. A registerColor call whose second argument is a single value (not a per-theme object) applies that value to all four themes.

## Expression functions (colorUtils.ts executeTransform; Color methods in base/common/color.ts)

Resolution happens against the active theme's final colour for the referenced key, so a user-set value is used before the default.

- transparent(x, f): multiplies the alpha of x by f (new alpha = a * f); RGB unchanged. 182 uses.
- withOpacity(x, o): sets the alpha of x to o, replacing (not scaling) its existing alpha.
- lighten(x, f): HSL: l = l + l*f (lightness scaled up, hue/saturation/alpha kept), clamped. 15 uses.
- darken(x, f): HSL: l = l - l*f. 12 uses.
- opaque(x, bg): x.makeOpaque(bg): if x has alpha<1 and bg is fully opaque, composite x over bg to an opaque colour (bg - a*(bg - x) per channel); otherwise x unchanged. If bg is unresolved, returns x. 18 uses.
- oneOf(a, b, ...): first argument that resolves to a defined colour (not null/undefined); undefined if none. 26 uses.
- ifDefinedThenElse(id, then, else): if the theme explicitly defines key id (theme.defines), use then, otherwise else. 1 use.
- lessProminent(x, bg, factor, transparency): if x unresolved: undefined; if bg unresolved: x with alpha*(factor*transparency); else if x is darker (relative luminance) than bg: lighter-towards-bg variant of x with factor scaled by (lumBg-lumX)/lumBg via lighten, else the analogous darken, then alpha multiplied by transparency. 2 uses, both in editor.selectionHighlightBackground (dark and light).
- mix(a, b, ratio): per-channel linear interpolation incl. alpha from a to b; ratio clamped 0..1 (0 = a, 1 = b, default 0.5). Used only as a raw object literal, see flagged list.
- themeColor(id): exists in colorUtils (resolves a key without user/transient overrides) but is not used by any default in these files.

## Flagged complex entries

- checkbox.disabled.background and checkbox.disabled.foreground (inputColors.ts): defaults are written in the source as a raw transform object, not a helper call. Encoded as mix(@checkbox.background, @checkbox.foreground, 0.33) and mix(@checkbox.foreground, @checkbox.background, 0.33); entries carry "flagged": true and the "raw" TS text. mix is not exported as a helper; it is only reachable via the object form.
- editor.selectionHighlightBackground (editorColors.ts): lessProminent(@editor.selectionBackground, @editor.background, 0.3, 0.6) in dark and light; needs a luminance comparison with the editor background (see formula above).
- list.focusHighlightForeground (listColors.ts), light theme, uses ifDefinedThenElse(@list.activeSelectionBackground, @list.highlightForeground, #BBE7FF): depends on whether the theme sets list.activeSelectionBackground, so 'unset' must be tracked per key, not per resolved colour.
- Constants resolved from local consts in editorColors.ts: merge.* keys (currentBaseColor etc. = transparent(#40C8AE|#40A6FF, 0.5) / transparent(#606060, 0.4); header/content/ruler transparencies 0.5, 0.4, 1).
- theme.ts contains recent 'modern*' / 'surface.*' keys (modernTab.*, modernEditorTab.*, modernSideBar.*, modernActivityBar.*, modernUI.*). Some are deprecated aliases (modernActivityBar.active*/hover*, default null). Several defaults use opaque(x, @editor.background). theme.ts also has TypeScript functions (getModernSideBarBackground, getModernUIShellBackground, WORKBENCH_BACKGROUND) that compute colours imperatively outside registerColor; these are NOT represented in the JSON. WORKBENCH_BACKGROUND (not customisable): dark #252526, light #F3F3F3, hcDark #000000, hcLight #FFFFFF.
- All-null keys and keys whose per-theme defaults differ in shape are kept as written; no value needed the 'raw' fallback other than the two checkbox keys.

## Requested keys not found

None. All requested keys were found: focusBorder, contrastBorder, contrastActiveBorder (baseColors.ts); foreground, disabledForeground, descriptionForeground, errorForeground, textLink.foreground (baseColors.ts); widget.border, widget.shadow, editor.*, editorWidget.*, editorError/Warning/Info.foreground (editorColors.ts); scrollbarSlider.* (miscColors.ts); inputValidation.* (9 keys, inputColors.ts); tab.* (29), panel.* (3), sideBar.* (4), sideBarSectionHeader.* (3), statusBar.* (8), titleBar.* (5), activityBar.* (8), editorGroup* (17 incl. editorGroupHeader.*) in theme.ts.
