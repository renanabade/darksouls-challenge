package com.renanabade.darksouls.core.run;

import java.util.List;

/** Which of the events that arrive are new. */
public final class RunIntake {
    private RunIntake() {}

    /**
     * The events to store, given the last number already stored. Those stored before are left out, so sending twice is harmless. After a
     * gap nothing is taken: the answer still says the last number stored, and the client sends again from there.
     */
    public static List<RunEvent> newEvents(int through, List<RunEvent> events) {
        var fresh = events.stream().filter(event -> event.number() > through).toList();
        return fresh.isEmpty() || fresh.getFirst().number() == through + 1 ? fresh : List.of();
    }
}
