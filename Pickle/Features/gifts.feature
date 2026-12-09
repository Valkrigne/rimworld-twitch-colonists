Feature: Gifted subs are counted once per gift, however Twitch sends them

  Background:
    Given the save "twitch-colonists-colony" is loaded
    And Twitch chat is simulated

  Scenario: a gift of several subs is one reward
    When "Erin" gifts 3 subs
    And I wait for the gifts to be counted
    Then colonists nicknamed "Erin1, Erin2, Erin3" arrive
    And "Erin" was rewarded with "3x colonist"

  Scenario: the announcement may come after the gifts
    When "Finn" gifts 3 subs, announced last
    And I wait for the gifts to be counted
    Then colonists nicknamed "Finn1, Finn2, Finn3" arrive
    And "Finn" was rewarded with "3x colonist"

  Scenario: gifts without an announcement still count
    When "Gus" gifts 2 subs without an announcement
    And I wait for the gifts to be counted
    Then colonists nicknamed "Gus1, Gus2" arrive

  Scenario: five gifted subs offer a supply crate or five colonists
    When "Hana" gifts 5 subs
    And I wait for the gifts to be counted
    Then the reward choice for "Hana" has 2 options
    And the reward choice for "Hana" offers "1x supply crate"
    And the reward choice for "Hana" offers "5x colonist"
    When I choose the reward "1x supply crate"
    Then "Hana" was rewarded with "1x supply crate"
    And no new colonist is nicknamed after "Hana"

  Scenario: ten gifted subs offer every mix of crates and colonists
    When "Kim" gifts 10 subs
    And I wait for the gifts to be counted
    Then the reward choice for "Kim" has 3 options
    And the reward choice for "Kim" offers "2x supply crate"
    And the reward choice for "Kim" offers "1x supply crate + 5x colonist"
    And the reward choice for "Kim" offers "10x colonist"
    When I choose the reward "1x supply crate + 5x colonist"
    Then "Kim" was rewarded with "1x supply crate + 5x colonist"
    And colonists nicknamed "Kim1, Kim2, Kim3, Kim4, Kim5" arrive

  Scenario: two viewers gifting at once get a reward each
    When "Rex" and "Sam" each gift 6 subs at once
    And I wait for the gifts to be counted
    Then there are 2 reward choices to make
    When I choose the reward "6x colonist"
    And I choose the reward "6x colonist"
    Then colonists nicknamed "Rex1, Rex2, Rex3, Rex4, Rex5, Rex6, Sam1, Sam2, Sam3, Sam4, Sam5, Sam6" arrive
    And "Rex" was rewarded with "6x colonist"
    And "Sam" was rewarded with "6x colonist"

  Scenario: anonymous gifts bring colonists with their own names
    When an anonymous viewer gifts 2 subs
    And I wait for the gifts to be counted
    Then 2 new colonists arrive
    And no new colonist is nicknamed after "AnAnonymousGifter"

  Scenario: a gift bigger than the colonist limit is allocated by hand
    Given a reward may give at most 3 colonists
    When "Ivy" gifts 4 subs
    And I wait for the gifts to be counted
    Then the reward choice for "Ivy" is allocated by hand

  Scenario: any preset over the limit means allocating by hand
    Given a reward may give at most 3 colonists
    When "Jack" gifts 7 subs
    And I wait for the gifts to be counted
    Then the reward choice for "Jack" is allocated by hand
