package com.renanabade.darksouls.server.live;

import com.renanabade.darksouls.core.run.RunJson;
import com.renanabade.darksouls.core.run.RunMessage;
import java.io.IOException;
import java.time.Duration;
import java.util.Map;
import java.util.Set;
import java.util.UUID;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.locks.ReentrantLock;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;
import org.springframework.web.socket.CloseStatus;
import org.springframework.web.socket.TextMessage;
import org.springframework.web.socket.WebSocketSession;
import tools.jackson.databind.json.JsonMapper;

/**
 * Who is watching each run, in memory: enough for one process. Every watcher reads what it lacks from the database, on a thread of its own,
 * so events always arrive in order and a slow one holds back neither the player nor the others.
 */
@Component
class Watchers {
    static final int MAX_PER_RUN = 200;

    /** Nothing happened for so long that the page is told to stop watching, until someone asks it to go on. */
    static final CloseStatus QUIET = new CloseStatus(4000, "quiet");

    private static final Logger LOG = LoggerFactory.getLogger(Watchers.class);
    private static final JsonMapper JSON = JsonMapper.builder().build();

    private final Map<UUID, Set<Watcher>> watching = new ConcurrentHashMap<>();
    private final LiveRuns runs;
    private final long quietNanos;

    Watchers(LiveRuns runs, @Value("${live.quiet}") Duration quiet) {
        this.runs = runs;
        quietNanos = quiet.toNanos();
    }

    final class Watcher {
        private final UUID run;
        private final WebSocketSession session;
        private final ReentrantLock turn = new ReentrantLock();
        private int through;
        private long lastNews = System.nanoTime();

        private Watcher(UUID run, WebSocketSession session) {
            this.run = run;
            this.session = session;
        }

        private void catchUp() {
            turn.lock();
            try {
                for (var next = runs.after(run, through); next != null && session.isOpen(); next = runs.after(run, through)) {
                    session.sendMessage(new TextMessage(next));
                    var events = JSON.readTree(next).get("events");
                    through = events.get(events.size() - 1).get("number").intValue();
                    lastNews = System.nanoTime();
                }
            } catch (IOException | RuntimeException error) {
                // Gone, or the database is away. The page connects again, and gets everything from the start.
                LOG.debug("A watcher of {} was lost", run, error);
                close(session, CloseStatus.SERVER_ERROR);
            } finally {
                turn.unlock();
            }
        }

        private void beat() {
            // Someone is writing to it right now, which does as well.
            if (!turn.tryLock()) return;
            try {
                if (System.nanoTime() - lastNews > quietNanos) close(session, QUIET);
                else if (session.isOpen()) session.sendMessage(new TextMessage(RunJson.write(new RunMessage.Received(through))));
            } catch (IOException | RuntimeException error) {
                LOG.debug("A watcher of {} was lost", run, error);
                close(session, CloseStatus.SERVER_ERROR);
            } finally {
                turn.unlock();
            }
        }
    }

    /** A connection where nothing is said is cut by the proxies on the way. A message, not a ping: a ping stops at the first of them. */
    @Scheduled(fixedRateString = "${live.heartbeat}")
    void beat() {
        for (var all : watching.values()) for (var watcher : all) Thread.startVirtualThread(watcher::beat);
    }

    /** Null when too many are watching. */
    Watcher add(UUID run, WebSocketSession session) {
        var watcher = new Watcher(run, session);
        var set = watching.compute(run, (id, current) -> {
            var all = current == null ? ConcurrentHashMap.<Watcher>newKeySet() : current;
            if (all.size() < MAX_PER_RUN) all.add(watcher);
            return all;
        });
        if (!set.contains(watcher)) return null;
        Thread.startVirtualThread(watcher::catchUp);
        return watcher;
    }

    void remove(Watcher watcher) {
        watching.computeIfPresent(watcher.run, (id, all) -> {
            all.remove(watcher);
            return all.isEmpty() ? null : all;
        });
    }

    /** Something new may be stored. */
    void tell(UUID run) {
        for (var watcher : watching.getOrDefault(run, Set.of())) Thread.startVirtualThread(watcher::catchUp);
    }

    static void close(WebSocketSession session, CloseStatus status) {
        try {
            session.close(status);
        } catch (IOException alreadyGone) {
            LOG.debug("Could not close a connection", alreadyGone);
        }
    }
}
