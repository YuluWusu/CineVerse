(function () {
    var form = document.getElementById('cv-chat-form');
    if (!form) return;

    var bubble = document.getElementById('cv-chat-bubble');
    var chatWindow = document.getElementById('cv-chat-window');
    var closeBtn = document.getElementById('cv-chat-close');
    var messagesEl = document.getElementById('cv-chat-messages');
    var inputEl = document.getElementById('cv-chat-input');
    var sendBtn = document.getElementById('cv-chat-send');

    function appendMessage(text, isUser) {
        var div = document.createElement('div');
        div.className = 'cv-chat-message ' + (isUser ? 'cv-chat-message-user' : 'cv-chat-message-bot');
        div.textContent = text;
        messagesEl.appendChild(div);
        messagesEl.scrollTop = messagesEl.scrollHeight;
        return div;
    }

    function openChat() {
        chatWindow.hidden = false;
        setTimeout(function () {
            inputEl.focus();
            messagesEl.scrollTop = messagesEl.scrollHeight;
        }, 50);
    }

    function closeChat() {
        chatWindow.hidden = true;
    }

    if (bubble) {
        bubble.addEventListener('click', function () {
            if (chatWindow.hidden) {
                openChat();
            } else {
                closeChat();
            }
        });
    }

    if (closeBtn) {
        closeBtn.addEventListener('click', closeChat);
    }

    form.addEventListener('submit', function (e) {
        e.preventDefault();

        var message = (inputEl.value || '').trim();
        if (!message) return;

        appendMessage(message, true);
        inputEl.value = '';
        sendBtn.disabled = true;

        var typingEl = appendMessage('Đang suy nghĩ...', false);

        var tokenInput = form.querySelector('input[name="__RequestVerificationToken"]');
        var body = new URLSearchParams();
        body.append('Message', message);
        if (tokenInput) {
            body.append('__RequestVerificationToken', tokenInput.value);
        }

        fetch(form.action, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                'X-Requested-With': 'XMLHttpRequest'
            },
            body: body.toString()
        })
            .then(function (res) {
                if (!res.ok) throw new Error('HTTP ' + res.status);
                return res.json();
            })
            .then(function (data) {
                if (data && data.success) {
                    typingEl.textContent = data.message || 'Không có phản hồi.';
                } else {
                    typingEl.textContent = (data && data.message) ? data.message : 'Không thể xử lý câu hỏi lúc này.';
                }
            })
            .catch(function () {
                typingEl.textContent = 'Không thể kết nối tới trợ lý CineVerse. Vui lòng thử lại.';
            })
            .finally(function () {
                sendBtn.disabled = false;
                messagesEl.scrollTop = messagesEl.scrollHeight;
                inputEl.focus();
            });
    });
})();
