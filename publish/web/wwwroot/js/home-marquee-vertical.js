// Đặt tại wwwroot/js/home-marquee-vertical.js
export function start(track, speed) {
    const panel = track?.parentElement;

    if (!panel) {
        return { stop() { } };
    }

    // Danh sách gồm 2 nửa giống nhau nên chạy từ -50% về 0 (đi xuống) là liền mạch
    const animation = track.animate(
        [{ transform: "translateY(-50%)" }, { transform: "translateY(0)" }],
        { duration: 1000, iterations: Infinity, easing: "linear" });

    // Giữ tốc độ không đổi (px/giây) khi chiều cao thay đổi
    const resize = () => {
        const distance = track.scrollHeight / 2;
        if (distance <= 0) return;

        const timing = animation.effect.getComputedTiming();
        const progress = timing.progress ?? 0;
        const duration = (distance / speed) * 1000;

        animation.effect.updateTiming({ duration });
        animation.currentTime = progress * duration;
    };

    const observer = new ResizeObserver(resize);
    observer.observe(track);
    resize();

    // Dừng khi rê chuột hoặc khi đang dùng bàn phím trong panel
    let hovering = false;
    let focused = false;
    let frame = 0;

    // Giảm / tăng tốc từ từ trong 0,6 giây thay vì dừng khựng
    const ramp = target => {
        cancelAnimationFrame(frame);
        const from = animation.playbackRate;
        const startedAt = performance.now();

        const step = now => {
            const k = Math.min(Math.max((now - startedAt) / 600, 0), 1);
            animation.playbackRate = from + (target - from) * k * (2 - k);
            if (k < 1) frame = requestAnimationFrame(step);
        };

        frame = requestAnimationFrame(step);
    };

    const sync = () => ramp(hovering || focused ? 0 : 1);

    const listeners = {
        pointerenter: () => { hovering = true; sync(); },
        pointerleave: () => { hovering = false; sync(); },
        focusin: e => { focused = e.target.matches(":focus-visible"); sync(); },
        focusout: () => { focused = false; sync(); }
    };

    for (const [name, handler] of Object.entries(listeners)) {
        panel.addEventListener(name, handler);
    }

    return {
        stop() {
            cancelAnimationFrame(frame);
            observer.disconnect();
            animation.cancel();
            for (const [name, handler] of Object.entries(listeners)) {
                panel.removeEventListener(name, handler);
            }
        }
    };
}