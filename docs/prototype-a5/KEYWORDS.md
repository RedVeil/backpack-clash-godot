# Spatial effects

Every physical offer carries its own permanent pattern and percent. The [roll table](patterns.md) gives all 23 patterns and ranges. **Lane** is military-only. All other rolls scale a useful quantity for every physical role. Army keywords change regular recruitment, defense keywords change HP and hit, economic keywords change both base outputs, and support keywords change the amount the site projects. Overlays have a fit rule instead of a roll.

## Reading the board

Pick up a site. Gold shows its keyword region and mint shows its support region. The inspector shows the number of matches, active bonus, effective output and incoming sources. When a piece moves, the preview recomputes the whole board, including shared food and targets outside the selected area. The inspector lists up to four changed sites, with two changed quantities apiece. The preview does not spend, reroll or publish anything.

![Reflection reversing a Blacksmith link](screenshots/socket.png)

Here the Blacksmith initially looks east. With Reflection it also sees the Barracks to the west. Its own Forward roll activates. The +28 armor effect grows to 32.48. Armor rounds down after addition, taking the Barracks from 8 to 40.

## Geometry

- Each selector unions the cells of the entire rotated footprint, then excludes the source. A neighboring item counts once per source, even if several of its tiles qualify. A diagonal neighbor may also touch an edge elsewhere. Empty and Filled explicitly count cells. Locked cells never count as empty.
- Rows and columns include every row or column occupied by the source. Gaps do not block these patterns. Radius uses Manhattan distance. Around includes the eight neighboring offsets. Linked follows orthogonal connections through sites of the same role. A Wildcard bridges roles and contributes military, economy and defense tags for diversity. It does not turn a farm into a troop source.
- Rotation starts facing east and turns clockwise. From every exposed front cell, Forward projects one step, TwoAhead projects exactly two and Ray stops at the first occupied cell in each beam. Ray crosses gaps. Magnification adds one layer to compatible patterns, extending a TwoAhead strip to distances two and three. Reflection unions the opposing direction. A target reached twice still counts once.
- Boundary means any side faces a locked cell, including an interior hole. Corner requires perpendicular locked sides on one cell. Enclosed requires a complete occupied side perimeter with no locked sides. Alone ignores diagonals. Center uses the middle one or two coordinates on each axis of the unlocked bounding rectangle. Depth counts complete pairs of columns from its left edge to the source's left edge.

## Evaluation order

1. Index active sites in instance order. Read owned gear, compute both spatial regions, resolve tags, find compatible targets and count keyword matches. The same layout drives combat and the inspector.
2. Multiply count by roll and the Perfectionist's 1.5 where applicable, capped at 80%. Calculate Boost sources first. They read their native keyword only. Sum incoming boosts for ordinary sites, clamp at 100%, multiply their keyword by one plus this boost and clamp the resulting percent at 120%. No Boost feeds another Boost.
3. Multiply the base output by level, commander base factor, one plus the effective keyword and eligible Amplification. Round outgoing support to two decimals. Sum separate sources. Recruitment support caps at +125%. HP, damage, movement and attack speed support each cap at +150%. Other modifiers include flat food, upkeep reduction, armor, range, gold, deployment copies and additional wave triggers.
4. Apply role-specific commander factors and gear, then food. Armor caps at 120, reach at 20, copies at five, delay at a minimum of three ticks. Round effective HP, hit and attack interval to nearest integer. Truncate positive fractional flat armor, reach, efficiency and copies after summation. Floor economy and food once across the board.
5. Cap regular troop rate at eight per site. Echo doubles regular output every third wave. Rally modifies regular output after a lane falls. First and Third add flat recruits on those waves. Cap the total contribution at ten before adding accumulated credit. Whole recruits deploy and the fractional remainder carries forward. Secondary damage never triggers further secondary attacks.

[Implementation](../../src/BackpackClash.Simulation/Kingdoms/Spatial.cs) · [All item roles and effect magnitudes](CATALOGUE.md)
