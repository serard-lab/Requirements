use result::{ValidatedResult, ValidationError};
use result_acceptance::{Sample, expect, with_every_sample};
use result_requirements::ids::AcState003;

#[test]
fn check() {
    with_every_sample!(copy_validation_error[_]);
}

fn copy_validation_error<T: Sample>() {
    // The result owns its error: what the caller keeps is a copy, which the result does not see change.
    let mut members = vec!["Field".to_string()];
    let failure = ValidatedResult::<T>::failure(ValidationError {
        error_message: Some("err".into()),
        member_names: members.clone(),
    });
    members.push("Other".into());
    expect!(
        AcState003,
        failure.is_failure() && failure.validation_results().len() == 1
    );
    expect!(
        AcState003,
        failure
            .validation_result()
            .is_some_and(|stored| stored.error_message.as_deref() == Some("err")
                && stored.member_names == ["Field"])
    );
    // A validation error without members is kept too.
    let bare = ValidatedResult::<T>::failure(ValidationError {
        error_message: Some("bare".into()),
        member_names: Vec::new(),
    });
    expect!(
        AcState003,
        bare.is_failure()
            && bare
                .validation_result()
                .is_some_and(|stored| stored.error_message.as_deref() == Some("bare")
                    && stored.member_names.is_empty())
    );
}
