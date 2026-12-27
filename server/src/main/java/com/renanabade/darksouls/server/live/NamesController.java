package com.renanabade.darksouls.server.live;

import com.renanabade.darksouls.core.World;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RestController;

/** What a page needs to put a run's events in words. */
@RestController
class NamesController {
    private final Names names;

    /** @param maps the areas each map holds: a run says only the map */
    record Names(Map<String, String> bosses, Map<String, List<String>> maps) {}

    NamesController(World world) {
        var bosses = new TreeMap<String, String>();
        world.bosses().values().forEach(boss -> bosses.put(boss.id(), boss.name()));
        var maps = new TreeMap<String, List<String>>();
        for (var area : world.areas().values()) maps.computeIfAbsent(area.map(), map -> new ArrayList<>()).add(area.name());
        names = new Names(bosses, maps);
    }

    @GetMapping("/api/live/names")
    Names names() {
        return names;
    }
}
