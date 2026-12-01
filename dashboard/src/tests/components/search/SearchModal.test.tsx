import '@testing-library/jest-dom';
import React from 'react';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import SearchModal from '@/components/search/SearchModal';
import AppliedFilter from '@/components/table-filter/AppliedFilter';

jest.mock('uuid', () => ({
  v4: () => 'test-uuid',
}));

jest.mock('jsoneditor-react', () => ({
  JsonEditor: ({ value, onChange }: any) => (
    <input
      data-testid="json-editor-textarea"
      value={JSON.stringify(value)}
      onChange={(e) => onChange && onChange(JSON.parse(e.target.value))}
    />
  ),
}));

describe('SearchModal', () => {
  const renderModal = (onSearch = jest.fn(), setVisible = jest.fn()) => {
    render(
      <SearchModal
        isSearchModalVisible={true}
        setIsSearchModalVisible={setVisible}
        onSearch={onSearch}
      />
    );
    return { onSearch, setVisible };
  };

  it('renders the text in data input with its label', async () => {
    renderModal();

    expect(await screen.findByTestId('search-data-query-input')).toBeInTheDocument();
    expect(screen.getByText('Text in data')).toBeInTheDocument();
  });

  it('submits the trimmed data query with the other filter values', async () => {
    const { onSearch, setVisible } = renderModal();

    const input = await screen.findByTestId('search-data-query-input');
    fireEvent.change(input, { target: { value: '  "new york" eng*  ' } });
    fireEvent.click(screen.getByRole('button', { name: /search/i }));

    await waitFor(() => {
      expect(onSearch).toHaveBeenCalledWith(
        expect.objectContaining({
          dataQuery: '"new york" eng*',
          labels: [],
          tags: [],
        })
      );
    });
    expect(setVisible).toHaveBeenCalledWith(false);
  });

  it('rejects submission when every field, including the data query, is empty', async () => {
    const { onSearch } = renderModal();

    const input = await screen.findByTestId('search-data-query-input');
    fireEvent.change(input, { target: { value: '   ' } });
    fireEvent.click(screen.getByRole('button', { name: /search/i }));

    await waitFor(() => {
      expect(screen.getAllByText('At least one field is required.').length).toBeGreaterThan(0);
    });
    expect(onSearch).not.toHaveBeenCalled();
  });
});

describe('AppliedFilter data query chip', () => {
  it('renders the DataQuery chip and clears it with the other filters', () => {
    const onClear = jest.fn();
    render(
      <AppliedFilter
        searchParams={{ Labels: [], DataQuery: 'alpha OR beta' }}
        totalRecords={3}
        onClear={onClear}
      />
    );

    expect(screen.getByText('Text in data:')).toBeInTheDocument();
    expect(screen.getByText('alpha OR beta')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /clear/i }));
    expect(onClear).toHaveBeenCalled();
  });

  it('does not render the DataQuery chip when no data query is applied', () => {
    render(<AppliedFilter searchParams={{ Labels: ['a'] }} totalRecords={1} onClear={jest.fn()} />);

    expect(screen.queryByText('Text in data:')).not.toBeInTheDocument();
  });
});
