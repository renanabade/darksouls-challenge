package com.renanabade.darksouls.core.run;

import com.fasterxml.jackson.annotation.JsonSubTypes;
import com.fasterxml.jackson.annotation.JsonTypeInfo;
import java.util.List;
import java.util.UUID;

/** What the client and the server say to each other about a run. The format is described in contract/run/README.md. */
@JsonTypeInfo(use = JsonTypeInfo.Id.NAME, property = "type")
@JsonSubTypes({
    @JsonSubTypes.Type(value = RunMessage.Hello.class, name = "hello"),
    @JsonSubTypes.Type(value = RunMessage.Events.class, name = "events"),
    @JsonSubTypes.Type(value = RunMessage.Received.class, name = "received"),
    @JsonSubTypes.Type(value = RunMessage.Refused.class, name = "refused")
})
public sealed interface RunMessage {
    /** The version of the contract. A new event or a changed meaning makes a new one; a new field that can be ignored does not. */
    int VERSION = 1;

    int MAX_EVENTS = 100;

    int MIN_KEY = 32;

    int MAX_KEY = 128;

    /**
     * The client's first message on every connection. It makes the run's id, so a run can start without a connection, and its key: a
     * secret that whoever writes to the run must know, and that no answer ever holds.
     */
    record Hello(int contract, UUID run, String key) implements RunMessage {
        public Hello {
            if (contract < 1) throw new IllegalArgumentException("\"contract\" must be at least 1");
            if (run == null) throw new IllegalArgumentException("\"run\" is missing");
            if (key == null || key.length() < MIN_KEY || key.length() > MAX_KEY) {
                throw new IllegalArgumentException("\"key\" must have " + MIN_KEY + " to " + MAX_KEY + " characters");
            }
        }
    }

    /** Events in a row, by number. */
    record Events(List<RunEvent> events) implements RunMessage {
        public Events {
            if (events == null || events.isEmpty()) throw new IllegalArgumentException("\"events\" is empty");
            if (events.size() > MAX_EVENTS) throw new IllegalArgumentException("at most " + MAX_EVENTS + " events in one message");
            for (var i = 0; i < events.size(); i++) {
                if (events.get(i) == null) throw new IllegalArgumentException("an event is null");
                if (i > 0 && events.get(i).number() != events.get(i - 1).number() + 1) {
                    throw new IllegalArgumentException("the events are not in a row");
                }
            }

            events = List.copyOf(events);
        }
    }

    /** The server's answer to both: it holds every event up to this number, and 0 is none. The client goes on from the next. */
    record Received(int through) implements RunMessage {
        public Received {
            if (through < 0) throw new IllegalArgumentException("\"through\" must be at least 0");
        }
    }

    /** The server will not take this, now or later: sending it again would not help. */
    record Refused(String reason) implements RunMessage {
        public Refused {
            if (reason == null || reason.isBlank()) throw new IllegalArgumentException("\"reason\" is missing");
        }
    }
}
