---
title: Avatar
subtitle: An easily stylable avatar component.
description: An unstyled Blazor avatar component that is easy to customize.
---

<demo name="avatar/hero"></demo>

## Anatomy

Assemble the parts:

```razor title="Anatomy"
<AvatarRoot>
    <AvatarImage Src="" />
    <AvatarFallback>LT</AvatarFallback>
</AvatarRoot>
```

`AvatarFallback` takes a `Delay`, in milliseconds or as a `TimeSpan`, so that an image that loads quickly never flashes the fallback first.

## Lazy-loaded images

By default, `AvatarImage` loads `Src` in the background and renders the `<img>` only once it has loaded. That does not work with `loading="lazy"`, which needs the element on the page to start loading.

Set `KeepMounted` to render the image element right away and let it load in place. Only the image that is actually displayed is requested:

```razor title="A lazy-loaded image"
<AvatarRoot>
    <AvatarFallback>LT</AvatarFallback>
    <AvatarImage KeepMounted="true" Src="/avatar.png" width="32" height="32" alt="" loading="lazy" />
</AvatarRoot>
```

### Stacking

With `KeepMounted`, the image and the fallback are both present until the image loads. The image is hidden from assistive technology until then, so the fallback provides the accessible name on its own.

Stack the two in the same box, and place `AvatarImage` after `AvatarFallback`. Both are positioned, so whichever comes later in the DOM paints on top. The fallback then shows through until the image covers it.

A loading image paints nothing, so the fallback shows through on its own. An image that failed to load paints a broken-image icon on top of it. Hide the image in either state with the `data-loading` and `data-error` attributes:

```css title="Stacked image and fallback"
.Avatar-Root {
  position: relative;
}

.Avatar-Image,
.Avatar-Fallback {
  position: absolute;
  inset: 0;
}

.Avatar-Image[data-loading],
.Avatar-Image[data-error] {
  visibility: hidden;
}
```

Avoid `display: none` here: an element without a box never intersects the viewport, so `loading="lazy"` would never fetch the image. `visibility` and `opacity` both keep lazy loading working.

### Prerendering

With `KeepMounted`, the image is part of the prerendered HTML and starts loading before the page becomes interactive. So is the fallback, which stays visible until the loading status is known. A cached image is displayed immediately, without an enter animation.

### Loading status

`OnLoadingStatusChange` receives the image's `ImageLoadingStatus` each time it changes: `Loading`, then `Loaded` or `Error`. It is never called with `Idle`, the status before an image reports one.

```razor title="Reacting to the loading status"
<AvatarRoot>
    <AvatarImage Src="@url" OnLoadingStatusChange="status => loaded = status == ImageLoadingStatus.Loaded" />
    <AvatarFallback>LT</AvatarFallback>
</AvatarRoot>
```

## API reference

### Root

<api part="AvatarRoot"></api>

### Image

<api part="AvatarImage"></api>

### Fallback

<api part="AvatarFallback"></api>
