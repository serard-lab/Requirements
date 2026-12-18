use crate::ValidationError;

#[derive(Debug)]
pub struct Grid {
    // The state goes here.
}

impl Grid {
    pub fn new() -> Self {
        todo!()
    }

    pub fn try_find(&mut self, name: &str) -> Option<i32> {
        let _ = name;
        todo!()
    }

    pub fn positions(&mut self) -> std::vec::IntoIter<i32> {
        todo!()
    }

    pub fn pairs(&mut self) -> Vec<(String, Option<i32>)> {
        todo!()
    }

    pub fn validate(&mut self, kind: &'static str) -> ValidationError {
        let _ = kind;
        todo!()
    }
}

impl Default for Grid {
    fn default() -> Self {
        Self::new()
    }
}

impl std::ops::Index<(i32, i32)> for Grid {
    type Output = String;

    fn index(&self, (row, column): (i32, i32)) -> &Self::Output {
        let _ = (row, column);
        todo!()
    }
}

impl std::ops::IndexMut<(i32, i32)> for Grid {
    fn index_mut(&mut self, (row, column): (i32, i32)) -> &mut Self::Output {
        let _ = (row, column);
        todo!()
    }
}
