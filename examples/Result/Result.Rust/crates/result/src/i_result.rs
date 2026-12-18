/// What every result tells: whether it is a success or a failure.
pub trait IResult {
    fn is_success(&self) -> bool;
    fn is_failure(&self) -> bool;
}
