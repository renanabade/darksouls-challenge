package com.renanabade.darksouls.server.live;

import java.util.UUID;
import org.springframework.stereotype.Component;
import org.springframework.web.socket.CloseStatus;
import org.springframework.web.socket.TextMessage;
import org.springframework.web.socket.WebSocketSession;
import org.springframework.web.socket.handler.TextWebSocketHandler;

/** The pages' side of a live run: they listen, and have nothing to say. */
@Component
class WatchHandler extends TextWebSocketHandler {
    private static final String WATCHER = "watcher";

    private final Watchers watchers;

    WatchHandler(Watchers watchers) {
        this.watchers = watchers;
    }

    @Override
    public void afterConnectionEstablished(WebSocketSession session) {
        var path = session.getUri().getPath();
        UUID run;
        try {
            run = UUID.fromString(path.substring(path.lastIndexOf('/') + 1));
        } catch (IllegalArgumentException notAnId) {
            Watchers.close(session, CloseStatus.POLICY_VIOLATION);
            return;
        }

        var watcher = watchers.add(run, session);
        if (watcher == null) Watchers.close(session, CloseStatus.SERVICE_OVERLOAD);
        else session.getAttributes().put(WATCHER, watcher);
    }

    @Override
    protected void handleTextMessage(WebSocketSession session, TextMessage message) {
        Watchers.close(session, CloseStatus.POLICY_VIOLATION);
    }

    @Override
    public void afterConnectionClosed(WebSocketSession session, CloseStatus status) {
        if (session.getAttributes().get(WATCHER) instanceof Watchers.Watcher watcher) watchers.remove(watcher);
    }
}
