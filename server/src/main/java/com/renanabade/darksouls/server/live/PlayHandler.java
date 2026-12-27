package com.renanabade.darksouls.server.live;

import com.renanabade.darksouls.core.run.RunJson;
import com.renanabade.darksouls.core.run.RunMessage;
import com.renanabade.darksouls.core.run.RunMessageException;
import java.io.IOException;
import org.springframework.stereotype.Component;
import org.springframework.web.socket.CloseStatus;
import org.springframework.web.socket.TextMessage;
import org.springframework.web.socket.WebSocketSession;
import org.springframework.web.socket.handler.TextWebSocketHandler;

/**
 * The client's side of a live run. The messages of one connection come one at a time. When the database is away the connection closes with
 * an error and nothing is answered: the client still holds its events, and sends them again.
 */
@Component
class PlayHandler extends TextWebSocketHandler {
    private static final String HELLO = "hello";

    private final LiveRuns runs;
    private final Watchers watchers;

    PlayHandler(LiveRuns runs, Watchers watchers) {
        this.runs = runs;
        this.watchers = watchers;
    }

    @Override
    protected void handleTextMessage(WebSocketSession session, TextMessage message) throws IOException {
        try {
            answer(session, new RunMessage.Received(take(session, RunJson.read(message.getPayload()))));
        } catch (RunMessageException | RunRefusedException refusal) {
            answer(session, new RunMessage.Refused(refusal.getMessage()));
            session.close(CloseStatus.POLICY_VIOLATION);
        }
    }

    private int take(WebSocketSession session, RunMessage message) {
        var known = (RunMessage.Hello) session.getAttributes().get(HELLO);
        return switch (message) {
            case RunMessage.Hello hello -> {
                if (known != null) throw new RunRefusedException("\"hello\" was already said");
                if (hello.contract() != RunMessage.VERSION) {
                    throw new RunRefusedException("this server speaks version " + RunMessage.VERSION + " of the contract, not " + hello.contract());
                }

                var through = runs.through(hello.run(), hello.key());
                session.getAttributes().put(HELLO, hello);
                yield through;
            }
            case RunMessage.Events events -> {
                if (known == null) throw new RunRefusedException("say \"hello\" first");
                var through = runs.append(known.run(), known.key(), events.events());
                watchers.tell(known.run());
                yield through;
            }
            default -> throw new RunRefusedException("only the server says this");
        };
    }

    private static void answer(WebSocketSession session, RunMessage message) throws IOException {
        session.sendMessage(new TextMessage(RunJson.write(message)));
    }
}
