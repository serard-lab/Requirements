use builder::{CancellationToken, IReferenceBuilder};
use builder_acceptance::{ProbeBuilder, expect, panics_with, wait};
use builder_requirements::ids::AcBuild007;

#[test]
fn check() {
    let cancelled = CancellationToken::new();
    cancelled.cancel();
    let builder = ProbeBuilder::new();
    expect!(
        AcBuild007,
        panics_with("The operation was canceled.", || {
            wait(builder.build_async(None, Some(&cancelled)));
        })
    );
    expect!(AcBuild007, builder.calls().is_empty());
    // A built builder has nothing left to do: it returns its reference.
    wait(builder.build_async(None, None));
    let again = wait(builder.build_async(None, Some(&cancelled)));
    expect!(
        AcBuild007,
        again.is_success() && again.value_or_throw() == builder.reference()
    );
}
