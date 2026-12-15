package com.uni.library.service;

import com.uni.library.db.Database;
import com.uni.library.model.Book;
import com.uni.library.model.Loan;
import com.uni.library.model.Member;

public class LoanService {
    private final Database db = Database.getInstance();

    public Loan lend(Book book, Member member) {
        // TODO: validate availability, save loan, set due date
        return null;
    }
}
