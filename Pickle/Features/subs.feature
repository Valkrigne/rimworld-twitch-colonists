Feature: Subs bring in colonists named after the subscriber

  Background:
    Given the save "twitch-colonists-colony" is loaded
    And Twitch chat is simulated

  Scenario: a sub brings a colonist nicknamed after the subscriber
    When "Alice" subscribes
    Then a colonist nicknamed "Alice" arrives
    And "Alice" was rewarded with "1x colonist"

  Scenario: subbing again brings a numbered colonist
    Given a colonist "Bob" exists
    When "Bob" resubscribes
    Then a colonist nicknamed "Bob2" arrives

  Scenario: a Prime sub counts like a Tier 1 sub
    When "Pip" subscribes with Prime
    Then a colonist nicknamed "Pip" arrives
    And "Pip" was rewarded with "1x colonist"

  Scenario: a Tier 2 sub is worth two colonists
    When "Tess" subscribes at tier 2
    Then colonists nicknamed "Tess1, Tess2" arrive

  Scenario: a Tier 3 sub is worth five points, so the streamer chooses
    When "Carol" subscribes at tier 3
    Then the reward choice for "Carol" has 2 options
    And the reward choice for "Carol" offers "1x supply crate"
    And the reward choice for "Carol" offers "5x colonist"
    When I choose the reward "5x colonist"
    Then colonists nicknamed "Carol1, Carol2, Carol3, Carol4, Carol5" arrive

  Scenario: points per sub multiplies every sub
    Given each sub is worth 2 points
    When "Dana" subscribes
    Then colonists nicknamed "Dana1, Dana2" arrive

  Scenario: a long name is cut to fit, leaving room for the number
    When "Alexandria_Smith" subscribes
    Then a colonist nicknamed "Alexandria_Smith" arrives
    When "Alexandria_Smith" resubscribes
    Then a colonist nicknamed "Alexandria_Smit2" arrives

  Scenario: the subscriber's chat color dyes their colonist's clothes
    Given "Gina" has the chat color "#D93030"
    When "Gina" subscribes
    Then a colonist nicknamed "Gina" arrives
    And the colonist "Gina" is dressed in the chat color of "Gina"
