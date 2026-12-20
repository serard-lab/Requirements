# The objects that the builders of Probes.psm1 make, as the specification's Item, Team and Member. A class that is
# the type argument of a C# base, as Item is in AbstractBuilder[Item], must come from another module than its builder.
using namespace System.Collections.Generic

# An item of the collections. The lists compare items by identity: an equal item is another item.
class Item {
    [string] $Name

    Item([string] $name) {
        $this.Name = $name
    }
}

# A team and its members, which refer to their team.
class Team {
    [string] $Name
    [List[Member]] $Members = [List[Member]]::new()

    Team([string] $name) {
        $this.Name = $name
    }
}

class Member {
    [string] $Name
    [Team] $Team

    Member([string] $name) {
        $this.Name = $name
    }
}
