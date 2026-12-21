import type { FileSource } from "./files";

const maximumFrames = 24;

function formatTime(seconds: number): string {
    const milliseconds = Math.round(seconds * 1000);
    const hours = Math.floor(milliseconds / 3_600_000);
    const minutes = Math.floor(milliseconds / 60_000) % 60;
    const rest = `${String(Math.floor(milliseconds / 1000) % 60).padStart(2, "0")}.${String(milliseconds % 1000).padStart(3, "0")}`;
    return hours > 0 ? `${String(hours)}:${String(minutes).padStart(2, "0")}:${rest}` : `${String(minutes)}:${rest}`;
}

function waitFor(video: HTMLVideoElement, event: string, signal: AbortSignal): Promise<void> {
    return new Promise((resolve, reject) => {
        const settled = new AbortController();
        const options = { signal: settled.signal };
        const finish = (action: () => void) => (): void => {
            settled.abort();
            action();
        };
        video.addEventListener(event, finish(resolve), options);
        video.addEventListener("error", finish(() => { reject(new Error("The browser can't decode this video.")); }), options);
        signal.addEventListener("abort", finish(() => { reject(new Error("The filmstrip is no longer needed.")); }), options);
        signal.throwIfAborted();
    });
}

// A second video element does the seeking, so drawing the strip never moves the preview.
async function drawFilmstrip(canvas: HTMLCanvasElement, url: string, duration: number, signal: AbortSignal): Promise<void> {
    const source = document.createElement("video");
    source.muted = true;
    source.preload = "auto";
    try {
        const loaded = waitFor(source, "loadeddata", signal);
        source.src = url;
        await loaded;

        const density = Math.min(globalThis.devicePixelRatio, 2);
        canvas.width = Math.round(canvas.clientWidth * density);
        canvas.height = Math.round(canvas.clientHeight * density);
        const context = canvas.getContext("2d");
        if (context === null || source.videoWidth === 0 || canvas.width === 0) {
            return;
        }

        const aspect = source.videoWidth / source.videoHeight;
        const count = Math.min(maximumFrames, Math.max(1, Math.round(canvas.width / (canvas.height * aspect))));
        const width = canvas.width / count;
        const scale = Math.max(width / source.videoWidth, canvas.height / source.videoHeight);
        const cropWidth = width / scale;
        const cropHeight = canvas.height / scale;
        for (let index = 0; index < count; index++) {
            const sought = waitFor(source, "seeked", signal);
            source.currentTime = duration * (index + 0.5) / count;
            await sought;
            context.drawImage(source, (source.videoWidth - cropWidth) / 2, (source.videoHeight - cropHeight) / 2,
                cropWidth, cropHeight, index * width, 0, width, canvas.height);
        }
    } finally {
        source.removeAttribute("src");
        source.load();
    }
}

export interface TimelineElements {
    readonly track: HTMLElement;
    readonly canvas: HTMLCanvasElement;
    readonly playhead: HTMLElement;
    readonly clock: HTMLElement;
    readonly video: HTMLVideoElement;
}

/** Links a trim timeline to its preview: frames along the track, a playhead, and seeking by pressing or dragging. */
export function attachTimeline(elements: TimelineElements, url: string, durationMilliseconds: number, release: () => void): FileSource {
    const { track, canvas, playhead, clock, video } = elements;
    const duration = durationMilliseconds / 1000;
    const attached = new AbortController();
    const options = { signal: attached.signal };
    let frame = 0;

    const showPosition = (): void => {
        const position = Math.min(video.currentTime, duration);
        playhead.style.left = `${String(100 * position / duration)}%`;
        clock.textContent = formatTime(position);
    };
    // timeupdate fires only about four times a second, which would make the playhead stutter during playback.
    const follow = (): void => {
        showPosition();
        frame = video.paused ? 0 : requestAnimationFrame(follow);
    };
    const onPlay = (): void => {
        cancelAnimationFrame(frame);
        follow();
    };
    video.addEventListener("play", onPlay, options);
    for (const event of ["seeking", "seeked", "timeupdate", "loadedmetadata"]) {
        video.addEventListener(event, showPosition, options);
    }

    const seek = (event: PointerEvent): void => {
        const bounds = track.getBoundingClientRect();
        const position = (event.clientX - bounds.left) / bounds.width;
        video.currentTime = duration * Math.min(1, Math.max(0, position));
    };
    track.addEventListener("pointerdown", event => {
        if (event.button === 0) {
            track.setPointerCapture(event.pointerId);
            seek(event);
        }
    }, options);
    track.addEventListener("pointermove", event => {
        if (track.hasPointerCapture(event.pointerId)) {
            seek(event);
        }
    }, options);

    let drawing: AbortController | undefined;
    let drawnWidth = 0;
    let redraw = 0;
    const draw = (): void => {
        drawing?.abort();
        drawing = new AbortController();
        drawnWidth = canvas.clientWidth;
        // The strip is decoration: a clip the browser can't decode is still trimmed on a plain track.
        drawFilmstrip(canvas, url, duration, drawing.signal).catch(() => undefined);
    };
    // Observing reports the first size too, which starts the first drawing.
    const resized = new ResizeObserver(() => {
        if (canvas.clientWidth > 0 && Math.abs(canvas.clientWidth - drawnWidth) > drawnWidth * 0.1) {
            clearTimeout(redraw);
            redraw = window.setTimeout(draw, drawnWidth === 0 ? 0 : 300);
        }
    });
    resized.observe(canvas);
    onPlay();

    return {
        dispose: () => {
            attached.abort();
            cancelAnimationFrame(frame);
            resized.disconnect();
            clearTimeout(redraw);
            drawing?.abort();
            release();
        },
    };
}
