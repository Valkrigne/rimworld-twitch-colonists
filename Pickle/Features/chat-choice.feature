Feature: With a bot account, viewers choose their own reward in chat

  Background:
    Given the save "twitch-colonists-colony" is loaded
    And Twitch chat is simulated

  Scenario: the gifter replies to the bot with a letter
    When "Kim" gifts 10 subs
    And I wait for the gifts to be counted
    Then the bot asked "Kim" to choose: "A: 2x supply crate, B: 1x supply crate + 5x colonist, C: 10x colonist"
    When "Kim" replies to the bot with "b"
    Then "Kim" was rewarded with "1x supply crate + 5x colonist"
    And colonists nicknamed "Kim1, Kim2, Kim3, Kim4, Kim5" arrive
    And there are 0 reward choices to make

  Scenario: the gifter mentions the bot with a letter
    When "Kim" gifts 5 subs
    And I wait for the gifts to be counted
    Then the bot asked "Kim" to choose: "A: 1x supply crate, B: 5x colonist"
    When "Kim" says "@testbot B" in chat
    Then colonists nicknamed "Kim1, Kim2, Kim3, Kim4, Kim5" arrive
    And the event log says "Kim chose B in chat: 5x colonist."

  Scenario: only the gifter's answer counts, and only when it's to the bot
    When "Kim" gifts 5 subs
    And I wait for the gifts to be counted
    And "Lee" replies to the bot with "a"
    And "Kim" says "a" in chat
    And "Kim" replies to the bot with "a please"
    And "Kim" replies to the bot with "d"
    Then there are 1 reward choices to make
    And no new colonist arrives

  Scenario: a choice still waiting behind another can be answered
    When "Rex" and "Sam" each gift 6 subs at once
    And I wait for the gifts to be counted
    Then there are 2 reward choices to make
    When "Sam" replies to the bot with "B"
    Then colonists nicknamed "Sam1, Sam2, Sam3, Sam4, Sam5, Sam6" arrive
    And there are 1 reward choices to make

  Scenario: a gift too big for the presets isn't asked in chat
    Given a reward may give at most 10 colonists
    When "Ivy" gifts 15 subs
    And I wait for the gifts to be counted
    Then the reward choice for "Ivy" is allocated by hand
    And the bot didn't ask "Ivy" to choose

  Scenario: a gift with more than 3 options isn't asked in chat
    Given a reward may give at most 20 colonists
    When "Ivy" gifts 15 subs
    And I wait for the gifts to be counted
    Then the reward choice for "Ivy" has 4 options
    And the bot didn't ask "Ivy" to choose

  Scenario: anonymous gifts aren't asked in chat
    When an anonymous viewer gifts 5 subs
    And I wait for the gifts to be counted
    Then there are 1 reward choices to make
    And the bot didn't ask "ananonymousgifter" to choose

  Scenario: the viewer gets time to answer before any popup
    Given viewers have 60 seconds to choose in chat
    When "Kim" gifts 5 subs
    And I wait for the gifts to be counted
    Then the reward choice for "Kim" is waiting for chat
    And the bot asked "Kim" to choose: "A: 1x supply crate, B: 5x colonist"
    And the choosing-in-chat panel lists "Kim"
    When "Kim" replies to the bot with "a"
    Then "Kim" was rewarded with "1x supply crate"
    And there are 0 reward choices to make
    And the choosing-in-chat panel is closed

  Scenario: the panel lists everyone choosing in chat
    Given viewers have 60 seconds to choose in chat
    When "Rex" and "Sam" each gift 6 subs at once
    And I wait for the gifts to be counted
    Then there are 2 reward choices to make
    And the choosing-in-chat panel lists "Rex, Sam"
    When "Rex" replies to the bot with "b"
    Then the choosing-in-chat panel lists "Sam"

  Scenario: with no answer in time, the popup comes up
    Given viewers have 5 seconds to choose in chat
    When "Kim" gifts 5 subs
    And I wait for the gifts to be counted
    Then the reward choice for "Kim" is waiting for chat
    And the reward choice for "Kim" has 2 options
    When "Kim" replies to the bot with "b"
    Then colonists nicknamed "Kim1, Kim2, Kim3, Kim4, Kim5" arrive

  Scenario: with no answer in time, a reward is picked at random
    Given viewers have 5 seconds to choose in chat
    And a viewer who doesn't answer in chat gets a random reward
    When "Kim" gifts 5 subs
    And I wait for the gifts to be counted
    Then the reward choice for "Kim" is waiting for chat
    And the event log says "Kim didn't choose in chat in time; picked"
    And there are 0 reward choices to make
