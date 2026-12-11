Feature: Where rewards arrive, and the dev-mode mass spawn

  Background:
    Given the save "twitch-colonists-colony" is loaded
    And Twitch chat is simulated

  Scenario: rewards land at the Twitch spawn point
    Given a Twitch spawn point is built
    When "Oli" subscribes
    Then the colonist "Oli" lands at the spawn point

  Scenario: without a spawn point, rewards land at the drop spot
    When "Pat" subscribes
    Then a colonist nicknamed "Pat" arrives
    And the event log says "No Twitch spawn point built"

  Scenario: the mass spawn numbers its colonists
    When I mass spawn 3 colonists nicknamed "Crew"
    Then colonists nicknamed "Crew1, Crew2, Crew3" arrive

  Scenario: a second mass spawn continues the numbers
    When I mass spawn 2 colonists nicknamed "Team"
    And I mass spawn 2 colonists nicknamed "Team"
    Then colonists nicknamed "Team1, Team2, Team3, Team4" arrive

  Scenario: a sub continues the numbers of mass-spawned colonists
    When I mass spawn 2 colonists nicknamed "Quinn"
    And "Quinn" subscribes
    Then a colonist nicknamed "Quinn3" arrives

  Scenario: every reward has an icon for the compact buttons
    Then every reward kind has an icon
