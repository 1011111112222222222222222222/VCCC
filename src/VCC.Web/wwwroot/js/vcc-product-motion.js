(() => {
    try {
        if (window.__vccProductMotionInitialized) return;
        window.__vccProductMotionInitialized = true;

        const CARD_SELECTOR = '.home-product-card, .product-card, .product.card, .product';
        const REDUCED_MOTION = Boolean(
            window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches
        );

        let activeCard = null;
        let rafId = null;

        function resolveCard(target) {
            if (!target) return null;
            const el = target instanceof Element ? target : target.parentElement;
            return el && typeof el.closest === 'function' ? el.closest(CARD_SELECTOR) : null;
        }

        function resetCard(card) {
            if (!card) return;
            if (rafId) {
                cancelAnimationFrame(rafId);
                rafId = null;
            }
            card.style.setProperty('--mx', '50%');
            card.style.setProperty('--my', '50%');
            card.style.setProperty('--rx', '0deg');
            card.style.setProperty('--ry', '0deg');
            card.classList.remove('is-hovering');
        }

        function applyTilt(card, clientX, clientY) {
            const rect = card.getBoundingClientRect();
            if (rect.width === 0 || rect.height === 0) return;

            const x = Math.min(Math.max(clientX - rect.left, 0), rect.width);
            const y = Math.min(Math.max(clientY - rect.top, 0), rect.height);

            const px = ((x / rect.width) * 100).toFixed(1);
            const py = ((y / rect.height) * 100).toFixed(1);
            const ry = (((x / rect.width) - 0.5) * 7).toFixed(2);
            const rx = ((0.5 - (y / rect.height)) * 7).toFixed(2);

            if (rafId) cancelAnimationFrame(rafId);
            rafId = requestAnimationFrame(() => {
                card.style.setProperty('--mx', `${px}%`);
                card.style.setProperty('--my', `${py}%`);
                card.style.setProperty('--rx', `${rx}deg`);
                card.style.setProperty('--ry', `${ry}deg`);
                card.classList.add('is-hovering');
            });
        }

        if (!REDUCED_MOTION) {
            document.addEventListener('pointermove', (e) => {
                if (e.pointerType === 'touch') return;

                const card = resolveCard(e.target);

                if (activeCard && activeCard !== card) {
                    resetCard(activeCard);
                    activeCard = null;
                }

                if (!card) return;
                activeCard = card;
                applyTilt(card, e.clientX, e.clientY);
            }, { passive: true });

            document.addEventListener('pointerout', (e) => {
                if (!activeCard) return;
                const related = e.relatedTarget;
                if (!related || !activeCard.contains(related)) {
                    resetCard(activeCard);
                    activeCard = null;
                }
            }, { passive: true });

            window.addEventListener('blur', () => {
                if (activeCard) {
                    resetCard(activeCard);
                    activeCard = null;
                }
            });
        }

        window.vccProductMotion = {
            reset: () => {
                resetCard(activeCard);
                activeCard = null;
            }
        };
    } catch (err) {
        console.warn('VCC Product Motion skipped:', err);
    }
})();
