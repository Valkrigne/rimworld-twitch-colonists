Feature: Cheers are banked per viewer until they make a point

  Background:
    Given the save "twitch-colonists-colony" is loaded
    And Twitch chat is simulated

  Scenario: small cheers add up
    When "Kim" cheers 300 bits
    Then no new colonist arrives
    And the event log says "Cheer from Kim: 300 bits (300 of 500 bits banked toward the next point)"
    When "Kim" cheers 300 bits
    Then a colonist nicknamed "Kim" arrives
    And the event log says "Cheer from Kim: 300 bits (100 of 500 bits banked toward the next point)"

  Scenario: a big cheer is worth several points
    When "Lou" cheers 1000 bits
    Then colonists nicknamed "Lou1, Lou2" arrive
    And "Lou" was rewarded with "2x colonist"

  Scenario: the bits per point setting sets the rate
    Given every 100 bits make a point
    When "Max" cheers 100 bits
    Then a colonist nicknamed "Max" arrives

  Scenario: cheers can be switched off
    Given bits don't count toward rewards
    When "Ned" cheers 5000 bits
    Then no new colonist arrives
    And no reward choice opens
