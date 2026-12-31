(function () {
    if (window.vccChatReady) return;
    window.vccChatReady = true;

    var sessionId = sessionStorage.getItem('vcc_chat_sid');
    if (!sessionId) {
        sessionId = 's_' + Date.now() + '_' + Math.random().toString(36).substring(2, 9);
        sessionStorage.setItem('vcc_chat_sid', sessionId);
    }
    var savedPhone = '';

    function el(id) { return document.getElementById(id); }

    function scrollDown() {
        var body = el('vcc-chat-body');
        if (body) body.scrollTop = body.scrollHeight;
    }

    function appendMsg(sender, text) {
        var body = el('vcc-chat-body');
        if (!body) return null;
        var row = document.createElement('div');
        row.className = 'msg ' + sender;
        var bubble = document.createElement('div');
        bubble.className = 'bubble';
        bubble.textContent = text;
        row.appendChild(bubble);
        body.appendChild(row);
        scrollDown();
        return bubble;
    }

    function send(message) {
        return fetch('/api/analytics/chat/send', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ SessionId: sessionId, Sender: 'Customer', Message: message, CustomerPhone: savedPhone || null })
        });
    }

    function getSmartReply(q) {
        var s = q.toLowerCase();
        function has(words) { return words.some(function (w) { return s.includes(w); }); }
        if (has(['s\u1ea7u', 'sau rieng', 'ri6', 'ri 6', 'ri-6', 'monthong']))
            return 'Dạ Vietcold Chain hiện có sẵn Sầu Riêng Sấy Thăng Hoa (giòn xốp, giữ trọn vị béo thơm tự nhiên) và Sầu Riêng Cấp Đông IQF (múi/cơm sầu riêng xuất khẩu). Anh/chị cần báo giá bán lẻ hay nhập sỉ/OEM số lượng lớn để em gửi bảng giá chi tiết ạ?';
        if (has(['sỉ', 'oem', 'xuất khẩu', 'wholesale']))
            return 'Dạ với đơn hàng sỉ / gia công nhãn riêng OEM, Vietcold Chain hỗ trợ MOQ linh hoạt, đầy đủ chứng nhận FDA, ISO 22000, HACCP và HALAL. Anh/chị để lại SĐT/Zalo hoặc gọi Hotline 0963.543.039 để nhận bảng giá sỉ chi tiết nhé!';
        if (has(['giao hàng', 'ship', 'vận chuyển']))
            return 'Dạ VCC giao hàng toàn quốc từ 24–48h. Đơn nội thành TP.HCM & Tây Ninh giao nhanh trong ngày, hàng được đóng gói chuẩn chống ẩm giữ trọn độ giòn xốp ạ!';
        if (has(['kho lạnh', 'bảo quản']))
            return 'Dạ hệ thống kho lạnh công nghiệp 15.000m² của VCC tại Tây Ninh và TP.HCM đạt chuẩn nhiệt độ âm sâu (-40°C đến +15°C). Anh/chị liên hệ Hotline/Zalo 0963.543.039 để khảo sát và nhận báo giá thuê kho nhé!';
        if (has(['giá', 'bán lẻ', 'mua']))
            return 'Dạ các dòng trái cây & sữa chua sấy thăng hoa đang có giá bán lẻ từ 39.000đ – 79.000đ/gói. Anh/chị có thể bấm "+ Giỏ hàng" ngay trên trang hoặc nhắn tên sản phẩm em báo giá chi tiết ạ!';
        return 'Dạ em đã ghi nhận câu hỏi của anh/chị! Anh/chị vui lòng để lại SĐT/Zalo hoặc gọi 0963.543.039 để được tư vấn chi tiết ạ.';
    }

    function getInstantQuickReply(q) {
        var s = q.toLowerCase().trim();
        if (s === 'tôi cần báo giá sản phẩm bán lẻ' || s === 'báo giá bán lẻ')
            return 'Dạ các dòng trái cây & sữa chua sấy thăng hoa đang có giá bán lẻ từ 39.000đ – 80.000đ/gói (Chuối sấy 39k, Sữa chua sấy 45k-50k, Sầu riêng sấy 65k-80k). Anh/chị muốn xem chi tiết dòng nào ạ?';
        if (s === 'tôi muốn nhập sỉ / oem xuất khẩu' || s === 'tư vấn nhập sỉ / oem')
            return 'Dạ với đơn hàng sỉ / gia công nhãn riêng OEM, Vietcold Chain hỗ trợ MOQ linh hoạt, đầy đủ chứng nhận FDA, ISO 22000, HACCP và HALAL. Anh/chị để lại SĐT/Zalo bên dưới hoặc gọi 0963.543.039 để em gửi bảng giá sỉ ngay ạ!';
        if (s === 'chính sách giao hàng như thế nào?' || s === 'chính sách giao hàng')
            return 'Dạ VCC giao hàng toàn quốc từ 24–48h. Đơn nội thành TP.HCM & Tây Ninh giao nhanh trong ngày, đóng gói chuẩn chống ẩm giữ trọn độ giòn xốp ạ!';
        return null;
    }

    async function askBot(text) {
        text = (text || '').trim();
        if (!text) return;
        var qr = el('vcc-quick-replies');
        if (qr) qr.style.display = 'none';

        appendMsg('me', text);

        // Trả lời tức thì 0ms cho các nút chọn nhanh phổ biến và vẫn lưu ngầm vào lịch sử chat
        var instant = getInstantQuickReply(text);
        if (instant) {
            appendMsg('bot', instant);
            send(text).catch(function () { });
            return;
        }

        var bubble = appendMsg('bot', 'Linh đang soạn tin...');
        var reply = '';
        try {
            var res = await send(text);
            if (res.ok) {
                var data = await res.json();
                reply = data.botReply || data.BotReply || '';
            }
        } catch (e) { console.warn('Chat API:', e); }

        if (bubble) {
            bubble.textContent = reply || getSmartReply(text);
            scrollDown();
        }
    }

    async function savePhone() {
        var input = el('vcc-chat-phone-input');
        if (!input) return;
        var value = input.value.trim();
        if (value.replace(/\D/g, '').length < 9) {
            appendMsg('bot', 'Anh/chị kiểm tra lại số điện thoại giúp em nhé.');
            return;
        }
        savedPhone = value;
        try {
            var res = await send('Khách để lại SĐT/Zalo: ' + value);
            if (!res.ok) throw new Error('HTTP ' + res.status);
            el('vcc-chat-phone-box').style.display = 'none';
            appendMsg('bot', 'Cảm ơn anh/chị! VCC sẽ liên hệ qua số ' + value + ' ạ.');
        } catch (e) {
            appendMsg('bot', 'Em chưa lưu được số. Anh/chị gọi giúp em Hotline/Zalo 0963.543.039 ạ.');
        }
    }

    function toggle(open) {
        el('vcc-chat-win').style.display = open ? 'flex' : 'none';
        el('vcc-chat-btn').style.display = open ? 'none' : 'flex';
    }

    document.addEventListener('click', function (e) {
        var btn = e.target.closest('#vcc-chat-root button');
        if (!btn) return;
        if (btn.id === 'vcc-chat-close-btn') toggle(false);
        else if (btn.id === 'vcc-chat-btn') toggle(true);
        else if (btn.id === 'vcc-chat-phone-btn') savePhone();
        else if (btn.dataset.q) askBot(btn.dataset.q);
    });

    document.addEventListener('submit', function (e) {
        if (e.target.id !== 'vcc-chat-form') return;
        e.preventDefault();
        var input = el('vcc-chat-input');
        var value = input.value;
        input.value = '';
        askBot(value);
    });
})();

