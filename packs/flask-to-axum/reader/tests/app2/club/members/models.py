from club import db


class Visit(db.Model):
    id = db.Column(db.Integer, primary_key=True)
    note = db.Column(db.String(20))

    def rename(self, note):
        self.note = note


class Basket(db.Model):
    id = db.Column(db.Integer, primary_key=True)

    def add(self, item):
        pass

    def append(self, item):
        pass

    def get(self, key):
        pass

    def count(self):
        return 0
