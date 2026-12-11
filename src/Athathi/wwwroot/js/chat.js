// Chat page helper.
// Real-time delivery through SignalR when the library is loaded; otherwise the page polls for new messages
// and posts through the JSON endpoint. The page always works, even without JavaScript (normal form post).
window.DSFChat = {
    startPolling: function (url, onMessages, everyMs) {
        return setInterval(function () {
            fetch(url, { headers: { "Accept": "application/json" } })
                .then(function (r) { return r.ok ? r.json() : []; })
                .then(onMessages)
                .catch(function () { /* ignore: try again on the next tick */ });
        }, everyMs || 5000);
    },

    initConversation: function (options) {
        var list = document.getElementById("chat-messages");
        var form = document.getElementById("chat-form");
        var input = document.getElementById("chat-input");
        if (!list || !form || !input) return;

        var token = form.querySelector('input[name="__RequestVerificationToken"]').value;
        var currentUserId = options.currentUserId;
        var conversationId = options.conversationId;

        function append(dto) {
            if (document.querySelector('[data-msg-id="' + dto.id + '"]')) return;
            var mine = dto.senderId.toLowerCase() === currentUserId.toLowerCase();
            var row = document.createElement("div");
            row.className = "chat-bubble " + (mine ? "mine" : "other");
            row.setAttribute("data-msg-id", dto.id);

            var who = document.createElement("div");
            who.className = "chat-who";
            who.textContent = dto.senderName;

            var text = document.createElement("div");
            text.textContent = dto.content;

            var when = document.createElement("div");
            when.className = "chat-time";
            when.textContent = new Date(dto.sentAt).toLocaleString();

            row.appendChild(who);
            row.appendChild(text);
            row.appendChild(when);
            list.appendChild(row);
            list.scrollTop = list.scrollHeight;
        }

        function postFallback(content) {
            fetch(options.sendUrl, {
                method: "POST",
                headers: { "Content-Type": "application/x-www-form-urlencoded", "X-Requested-With": "XMLHttpRequest" },
                body: "content=" + encodeURIComponent(content) + "&__RequestVerificationToken=" + encodeURIComponent(token)
            }).then(function (r) { return r.ok ? r.json() : null; })
              .then(function (dto) { if (dto) append(dto); })
              .catch(function () { /* the message stays in the box */ });
        }

        var connection = null;
        if (window.signalR) {
            connection = new signalR.HubConnectionBuilder()
                .withUrl(options.hubUrl)
                .withAutomaticReconnect()
                .build();
            connection.on("message", append);
            connection.start()
                .then(function () { return connection.invoke("JoinConversation", conversationId); })
                .catch(function () { connection = null; startPolling(); });
        } else {
            startPolling();
        }

        function startPolling() {
            DSFChat.startPolling(options.messagesUrl, function (messages) {
                messages.forEach(append);
            }, 4000);
        }

        form.addEventListener("submit", function (event) {
            event.preventDefault();
            var content = input.value.trim();
            if (!content) return;
            input.value = "";

            if (connection) {
                connection.invoke("SendMessage", conversationId, content).catch(function () { postFallback(content); });
            } else {
                postFallback(content);
            }
        });

        list.scrollTop = list.scrollHeight;
    }
};
