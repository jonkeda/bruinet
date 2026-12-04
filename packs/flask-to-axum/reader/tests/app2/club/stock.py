from club import db


class Stamped(db.Model):
    __abstract__ = True

    id = db.Column(db.Integer, primary_key=True)

    def touch(self):
        pass


class Noted:
    note = db.Column(db.String(30))

    def clear(self):
        self.note = None


class Crate(Noted, Stamped):
    label = db.Column(db.String(20), nullable=False)

    def refresh(self):
        self.touch()
        self.clear()
