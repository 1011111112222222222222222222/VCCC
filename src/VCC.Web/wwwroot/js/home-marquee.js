// Đặt file này tại: wwwroot/js/home-marquee.js
export function start(track, speed) {
    let x = 0;
    let last = performance.now();
    let frameId;
    const canHover = window.matchMedia('(hover: hover)').matches;

    function frame(now) {
        const seconds = Math.min(now - last, 100) / 1000;
        last = now;

        const items = track.children;
        // Chỉ dừng khi đang trỏ vào nút "Giỏ hàng" hoặc đang dùng bàn phím
        const paused = (canHover && track.querySelector('.vcc-below-buy-add:hover'))
            || track.querySelector(':focus-visible');

        if (!paused && items.length > 1) {
            const loopWidth = items[items.length / 2].offsetLeft - items[0].offsetLeft;
            if (loopWidth > 0) {
                x = (x + speed * seconds) % loopWidth;
                track.style.setProperty('transform', `translate3d(${-x}px, 0, 0)`, 'important');
            }
        }

        frameId = requestAnimationFrame(frame);
    }

    frameId = requestAnimationFrame(frame);

    return { stop: () => cancelAnimationFrame(frameId) };
}