package com.renanabade.darksouls.core.run;

import com.fasterxml.jackson.annotation.JsonProperty;
import com.fasterxml.jackson.annotation.JsonSubTypes;
import com.fasterxml.jackson.annotation.JsonTypeInfo;
import java.time.Instant;

/**
 * Something that happened in a run. The number orders the events of one run, from 1 and without gaps: it is what lets a client send an
 * event again without it counting twice. The time is the client's clock, to show and never to order by.
 */
@JsonTypeInfo(use = JsonTypeInfo.Id.NAME, property = "type")
@JsonSubTypes({
    @JsonSubTypes.Type(value = RunEvent.Started.class, name = "started"),
    @JsonSubTypes.Type(value = RunEvent.Death.class, name = "death"),
    @JsonSubTypes.Type(value = RunEvent.MapEntered.class, name = "map-entered"),
    @JsonSubTypes.Type(value = RunEvent.FightStarted.class, name = "fight-started"),
    @JsonSubTypes.Type(value = RunEvent.FightLost.class, name = "fight-lost"),
    @JsonSubTypes.Type(value = RunEvent.FightEscaped.class, name = "fight-escaped"),
    @JsonSubTypes.Type(value = RunEvent.BossDefeated.class, name = "boss-defeated"),
    @JsonSubTypes.Type(value = RunEvent.RuleBroken.class, name = "rule-broken"),
    @JsonSubTypes.Type(value = RunEvent.Ended.class, name = "ended")
})
public sealed interface RunEvent {
    int number();

    Instant at();

    /** Whether the client makes the rules hold in the game, or only watches it. */
    enum Mode {
        @JsonProperty("enforce")
        ENFORCE,
        @JsonProperty("observe")
        OBSERVE
    }

    /** Where the events come from. A simulated run must never reach the ranking. */
    enum Source {
        @JsonProperty("game")
        GAME,
        @JsonProperty("simulator")
        SIMULATOR
    }

    enum Outcome {
        @JsonProperty("finished")
        FINISHED,
        @JsonProperty("failed")
        FAILED,
        @JsonProperty("abandoned")
        ABANDONED
    }

    /** Always event 1, and only event 1. */
    record Started(int number, Instant at, String code, Mode mode, Source source) implements RunEvent {
        public Started {
            check(number, at);
            if (number != 1) throw new IllegalArgumentException("\"started\" must be event 1");
            requireText(code, "code");
            require(mode, "mode");
            require(source, "source");
        }
    }

    /** @param deaths the run's deaths so far, this one included: the total stays right if the client missed one */
    record Death(int number, Instant at, int deaths) implements RunEvent {
        public Death {
            checkLater(number, at);
            if (deaths < 1) throw new IllegalArgumentException("\"deaths\" must be at least 1");
        }
    }

    /** @param map a map as the game's files name it, "m10_01": it may hold more than one area, and the game does not say which */
    record MapEntered(int number, Instant at, String map) implements RunEvent {
        public MapEntered {
            checkLater(number, at);
            requireText(map, "map");
            if (!map.matches("m[0-9]{2}_[0-9]{2}")) throw new IllegalArgumentException("\"map\" must look like m10_01");
        }
    }

    /**
     * An attempt against a boss, as the manual counts them, unless it ends as {@link FightEscaped}.
     *
     * @param boss an id of bosses.json
     */
    record FightStarted(int number, Instant at, String boss) implements RunEvent {
        public FightStarted {
            checkLater(number, at);
            requireText(boss, "boss");
        }
    }

    /**
     * The fight is over and the boss lives: the player died, went away or left the game.
     *
     * @param boss an id of bosses.json
     */
    record FightLost(int number, Instant at, String boss) implements RunEvent {
        public FightLost {
            checkLater(number, at);
            requireText(boss, "boss");
        }
    }

    /**
     * The player fled alive from a boss where the game means them to, so the fight was no attempt.
     *
     * @param boss an id of bosses.json
     */
    record FightEscaped(int number, Instant at, String boss) implements RunEvent {
        public FightEscaped {
            checkLater(number, at);
            requireText(boss, "boss");
        }
    }

    /** @param boss an id of bosses.json */
    record BossDefeated(int number, Instant at, String boss) implements RunEvent {
        public BossDefeated {
            checkLater(number, at);
            requireText(boss, "boss");
        }
    }

    /** @param rule the rule's number in the manual */
    record RuleBroken(int number, Instant at, int rule) implements RunEvent {
        public RuleBroken {
            checkLater(number, at);
            if (rule < 1) throw new IllegalArgumentException("\"rule\" must be at least 1");
        }
    }

    /** Always the last event. */
    record Ended(int number, Instant at, Outcome outcome) implements RunEvent {
        public Ended {
            checkLater(number, at);
            require(outcome, "outcome");
        }
    }

    private static void check(int number, Instant at) {
        if (number < 1) throw new IllegalArgumentException("\"number\" must be at least 1");
        require(at, "at");
    }

    private static void checkLater(int number, Instant at) {
        check(number, at);
        if (number == 1) throw new IllegalArgumentException("event 1 must be \"started\"");
    }

    private static void require(Object value, String name) {
        if (value == null) throw new IllegalArgumentException("\"" + name + "\" is missing");
    }

    private static void requireText(String value, String name) {
        if (value == null || value.isBlank()) throw new IllegalArgumentException("\"" + name + "\" is missing");
    }
}
