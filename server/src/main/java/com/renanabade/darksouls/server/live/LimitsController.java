package com.renanabade.darksouls.server.live;

import com.renanabade.darksouls.core.World;
import com.renanabade.darksouls.core.generation.ChallengeCode;
import com.renanabade.darksouls.core.generation.Generator;
import com.renanabade.darksouls.server.config.ApiErrors;
import java.util.Map;
import java.util.TreeMap;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.RestController;

/** The rules of a challenge that a client can judge by itself while it is played. */
@RestController
class LimitsController {
    private final World world;

    /**
     * @param code the challenge, in the one form its code has
     * @param rules how many rules the challenge has, so the client can say how many it does not watch
     * @param deaths how many deaths the run may have; null when there is no such rule
     * @param attempts how many fights may be started against a boss, by its id
     */
    record Limits(String code, int rules, Integer deaths, Map<String, Integer> attempts) {}

    LimitsController(World world) {
        this.world = world;
    }

    @GetMapping("/api/live/limits/{code}")
    ResponseEntity<Object> limits(@PathVariable String code) {
        var reading = ChallengeCode.decode(world, code);
        if (!reading.ok()) return ApiErrors.validation("code", reading.problem());
        if (!reading.decoded().isCurrent()) {
            return ApiErrors.validation("code", "this code was made by another version of the generator, and gives another challenge now");
        }

        var challenge = Generator.generate(world, reading.decoded().config());
        Integer deaths = null;
        var attempts = new TreeMap<String, Integer>();
        for (var order : challenge.orders()) {
            switch (order.template().id()) {
                case "run-lives" -> deaths = order.args().number("deaths");
                case "counted-attempts" -> attempts.merge(order.args().text("boss"), order.args().number("attempts"), Math::min);
                default -> {}
            }
        }

        return ResponseEntity.ok(new Limits(challenge.code(), challenge.orders().size(), deaths, attempts));
    }
}
