package com.renanabade.darksouls.core;

/**
 * A place name of the game, grouping regions.
 *
 * @param map the map it is in, as the game's files name it: m10_01
 */
public record Area(String id, String name, String map, boolean dlc) {
    /** A place name's number begins with its map's: 1010 and 1011 are both in m10_01. */
    static String mapOf(int placeNameId) {
        return "m%02d_%02d".formatted(placeNameId / 100, placeNameId / 10 % 10);
    }
}
