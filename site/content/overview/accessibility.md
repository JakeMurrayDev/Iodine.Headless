---
title: Accessibility
subtitle: Learn how to make the most of the components' accessibility features and guidelines.
description: The accessibility features Iodine Headless Blazor handles for you, and what your application still needs to provide.
---

Accessibility is a top priority. The components handle many complex accessibility details, including ARIA attributes, roles, pointer interactions, keyboard navigation and focus management, as Base UI does. The goal is an accessible user experience out of the box, with parameters to configure it.

This page highlights some of the key accessibility features, and the parts of accessibility your application still has to provide.

## Keyboard navigation

The components follow the [WAI-ARIA Authoring Practices](https://www.w3.org/WAI/ARIA/apg/) to provide keyboard accessibility out of the box. This is critical for people who have difficulty using a pointer device, and it also matters to people who prefer the keyboard or another input mode.

Many components support the arrow keys, typing to jump to an item, <kbd>Home</kbd>, <kbd>End</kbd>, <kbd>Enter</kbd> and <kbd>Esc</kbd>. The keyboard, pointer, focus and dismissal handling runs in JavaScript in the browser, under both the Server and WebAssembly render modes.

## Focus management

The components move focus automatically after a user interaction, for example into a dialog when it opens and back to its trigger when it closes. Popups such as [Dialog](/components/dialog), [Popover](/components/popover) and [Drawer](/components/drawer) take `InitialFocus` and `FinalFocus` parameters to choose where focus goes instead.

While the components manage focus, it's your responsibility to show it visually. Style the `:focus` or `:focus-visible` CSS pseudo-classes for that. WCAG provides [guidelines on focus appearance](https://www.w3.org/WAI/WCAG22/Understanding/focus-appearance).

## Color contrast

When styling elements, meet the minimum requirements for color contrast between each foreground element and its background. Unless your application has strict requirements around compliance with current standards, consider following [APCA](https://apcacontrast.com/).

## Accessible labels

[Form](/components/form), [Field](/components/field), [Fieldset](/components/fieldset) and [Input](/components/input) associate labels, descriptions and error messages with their form controls automatically. You can also use the native HTML `<label>` element to give context to an input.

Most applications also present custom controls that need accessible names from markup such as `alt`, `aria-label` or `aria-labelledby`. Parts pass these attributes through to the element they render. WAI-ARIA provides guidelines on [providing accessible names](https://www.w3.org/TR/wai-aria-1.2/#namecalculation) to custom controls.

## Testing

The behaviour, including roles, ARIA attributes, keyboard navigation and focus, is specified per component from Base UI's implementation and its tests. The attributes the components render are checked by component tests, and everything that happens in the browser (keyboard, focus, dismissal, positioning) is checked by browser tests that run once under each interactive render mode, Server and WebAssembly.
