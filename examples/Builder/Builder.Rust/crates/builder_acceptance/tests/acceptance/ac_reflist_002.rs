use builder::{Reference, ReferenceList};
use builder_acceptance::{Item, expect, panics_with};
use builder_requirements::ids::AcReflist002;

#[test]
fn check() {
    let (ab, unresolved_sibling, abc) = (Item::new("ab"), Item::new("ab"), Item::new("abc"));
    let unresolved = Reference::<Item>::unresolved();
    let first = Reference::resolved_to(ab.clone());
    let list = ReferenceList::with_references([
        first.clone(),
        unresolved.clone(),
        Reference::resolved_to(abc.clone()),
    ]);
    expect!(
        AcReflist002,
        list.any()
            && list.any_matching(|item| item.name() == "abc")
            && !list.any_matching(|item| item.name() == "x")
    );
    expect!(
        AcReflist002,
        !ReferenceList::<Item>::new().any() && !ReferenceList::with_references([unresolved]).any()
    );
    // All is false as soon as one reference is unresolved, and true for an empty list.
    expect!(
        AcReflist002,
        !list.all(|item| item.name().len() >= 2) && ReferenceList::<Item>::new().all(|_| false)
    );
    expect!(
        AcReflist002,
        ReferenceList::with_references([first.clone(), Reference::resolved_to(abc.clone())])
            .all(|item| item.name().len() >= 2)
    );
    expect!(
        AcReflist002,
        list.r#where(|item| item.name().len() > 2) == [abc.clone()]
            && list.select(|item| item.name().len()) == [2, 3]
    );
    // Items are found by identity: an equal item is another item.
    expect!(
        AcReflist002,
        list.contains(&ab) && !list.contains(&unresolved_sibling)
    );
    expect!(
        AcReflist002,
        list.contains_reference(&first) && !list.contains_reference(&Reference::resolved_to(ab))
    );
    // An index counts the unresolved references too.
    expect!(AcReflist002, list.index_of(&abc) == 2);
    expect!(
        AcReflist002,
        panics_with("Item not found", || {
            list.index_of(&unresolved_sibling);
        })
    );
}
